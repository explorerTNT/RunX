#!/usr/bin/env python3
# SPDX-License-Identifier: AGPL-3.0-only
#
# Построение документа списка и заголовка контейнера написано по коду OpenPak nx-bcat
# (https://github.com/openpak/nx-bcat): nativebcat/service.go и bcatcontainer/container.go.
# Copyright (C) OpenPak contributors, лицензия AGPL-3.0-only.
# Изменён RunX 26 декабря 2026: переписан на Python для deploy/bcat, выпущен под AGPL-3.0-only.
# Текст лицензии: src/RunX.Npln/proto/LICENSE в корне репозитория.
"""Собирает подписанный список данных игры (BCAT) для раздачи обратным прокси.

Консоль ждёт список в контейнере с подписью RSA-2048 (PKCS#1 v1.5, SHA-256): заголовок 0x120 байт,
подпись внутри заголовка по смещению 0x20, за заголовком полезная нагрузка открытым текстом.
Порядок полей и вид записей взяты из открытой реализации OpenPak (nx-bcat/nativebcat/service.go,
nx-bcat/bcatcontainer/container.go). Контейнер без каталогов проверен RunX на настоящей консоли
26 декабря 2026 (прошивка 22.5.0), записи пустых каталогов OpenPak проверил на консоли с Tetris 99.

Подпись ставит openssl. Закрытый ключ читается по пути из аргумента и нигде не выводится.

Пример:

  python3 deploy/bcat/tools/build_list.py --title 0100c2500fc20000 \\
      --key ~/Documents/RunX-ca/bcat-key.pem --public-key deploy/bcat/runx-bcat-public.pem \\
      --directory ap-default --directory eu-default --directory jp-default --directory us-default \\
      --output deploy/bcat/nx_data_0100c2500fc20000.container
"""

import argparse
import hashlib
import re
import shutil
import struct
import subprocess
import sys
import tempfile
from pathlib import Path

HEADER_SIZE = 0x120
SIGNATURE_OFFSET = 0x20
SIGNATURE_SIZE = 0x100
MAX_PAYLOAD = 4 << 20
TITLE_ID = re.compile(r"^[0-9a-f]{16}$")
DIRECTORY_NAME = re.compile(r"^[A-Za-z0-9._-]{1,64}$")


def text(value: str) -> bytes:
    """Строка msgpack: fixstr, str8, str16 или str32."""
    data = value.encode("utf-8")
    if len(data) < 32:
        return bytes([0xA0 | len(data)]) + data
    if len(data) <= 255:
        return b"\xD9" + bytes([len(data)]) + data
    if len(data) <= 0xFFFF:
        return b"\xDA" + struct.pack(">H", len(data)) + data
    return b"\xDB" + struct.pack(">I", len(data)) + data


def sequence(prefix: int, items: list[bytes]) -> bytes:
    """Массив (префикс 0x90) или таблица (префикс 0x80): до 15 элементов в компактной форме."""
    if len(items) < 16:
        return bytes([prefix | len(items)]) + b"".join(items)
    tag = 0xDC if prefix == 0x90 else 0xDE
    return bytes([tag]) + struct.pack(">H", len(items)) + b"".join(items)


def table(pairs: list[tuple[str, bytes]]) -> bytes:
    return sequence(0x80, [text(key) + value for key, value in pairs])


def digest_text(data: bytes) -> str:
    """Дайджест каталога: MD5 в виде двух 64-битных слов, прочитанных младшими байтами вперёд.

    Это метка редакции для консоли, а не защита данных: так её считает консоль и OpenPak.
    """
    digest = hashlib.md5(data).digest()
    return "%016x%016x" % (int.from_bytes(digest[:8], "little"), int.from_bytes(digest[8:], "little"))


def directory(name: str) -> bytes:
    """Запись пустого каталога: игра, синхронизирующая каталог по имени, завершает синхронизацию успешно."""
    entries = sequence(0x90, [])
    return table([
        ("name", text(name)),
        ("mode", text("sync")),
        ("digest", text(digest_text(entries))),
        ("data_list", entries),
    ])


def list_document(title: str, directories: list[str]) -> bytes:
    """Документ списка.

    Поля до `directories` обязательны: разборщик консоли отказывает в начале `directories`, если не прочитал
    `topic_id`, `service_status`, `na_required` и `required_application_version`.
    """
    return table([
        ("topic_id", text("nx_data_" + title)),
        ("service_status", text("in_service")),
        ("na_required", b"\xC2"),
        ("test_distribution", b"\xC2"),
        ("required_application_version", b"\xCF" + bytes(8)),
        ("directories", sequence(0x90, [directory(name) for name in directories])),
    ])


def container(payload: bytes, signature: bytes) -> bytes:
    """Контейнер: магия bcat, версия 1, шифрование 0 (открытый текст), подпись 1, индекс секрета 0."""
    if not 0 < len(payload) <= MAX_PAYLOAD:
        raise ValueError("размер полезной нагрузки вне допустимых границ")
    if len(signature) != SIGNATURE_SIZE:
        raise ValueError("подпись не RSA-2048")
    header = bytearray(HEADER_SIZE)
    header[0:4] = b"bcat"
    header[4], header[5], header[6], header[7] = 1, 0, 1, 0
    header[SIGNATURE_OFFSET:HEADER_SIZE] = signature
    return bytes(header) + payload


def openssl(*arguments: str) -> subprocess.CompletedProcess:
    return subprocess.run(arguments, capture_output=True, text=True)


def sign(payload: bytes, key: Path, public_key: Path, tool: str) -> bytes:
    """Подписывает полезную нагрузку и сразу проверяет подпись открытым ключом."""
    with tempfile.TemporaryDirectory(prefix="runx-bcat-") as folder:
        source = Path(folder) / "list.payload"
        signature = Path(folder) / "list.sig"
        source.write_bytes(payload)
        done = openssl(tool, "dgst", "-sha256", "-sign", str(key), "-out", str(signature), str(source))
        if done.returncode != 0 or not signature.exists():
            raise ValueError("openssl не подписал документ (код %d)" % done.returncode)
        result = signature.read_bytes()
        check = openssl(tool, "dgst", "-sha256", "-verify", str(public_key), "-signature", str(signature), str(source))
        if check.returncode != 0 or "Verified OK" not in check.stdout:
            raise ValueError("подпись не прошла проверку открытым ключом")
    return result


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--title", required=True, help="идентификатор игры, 16 шестнадцатеричных цифр")
    parser.add_argument("--directory", action="append", default=[], metavar="ИМЯ",
                        help="каталог в списке, пустой, с режимом sync; можно повторить")
    parser.add_argument("--key", required=True, type=Path, help="закрытый ключ подписи RSA-2048, хранится у владельца проекта")
    parser.add_argument("--public-key", required=True, type=Path, help="открытый ключ для проверки подписи")
    parser.add_argument("--output", required=True, type=Path, help="куда записать контейнер")
    parser.add_argument("--openssl", default=shutil.which("openssl") or "openssl", help="путь к openssl")
    arguments = parser.parse_args()

    title = arguments.title.lower()
    if not TITLE_ID.match(title):
        parser.error("--title: нужно 16 шестнадцатеричных цифр")
    for name in arguments.directory:
        if not DIRECTORY_NAME.match(name):
            parser.error("--directory: недопустимое имя каталога")
    directories = sorted(set(arguments.directory))

    payload = list_document(title, directories)
    signature = sign(payload, arguments.key, arguments.public_key, arguments.openssl)
    body = container(payload, signature)
    arguments.output.write_bytes(body)

    print("topic_id: nx_data_%s" % title)
    print("каталоги: %s" % (", ".join(directories) if directories else "нет"))
    print("полезная нагрузка: %d байт, контейнер: %d байт" % (len(payload), len(body)))
    print("sha256: %s" % hashlib.sha256(body).hexdigest())
    print("файл: %s" % arguments.output)
    return 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except (ValueError, OSError) as failure:
        print("Ошибка: %s" % failure, file=sys.stderr)
        sys.exit(1)
