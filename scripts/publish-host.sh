#!/bin/bash
# Собирает хост RunX для сервера (linux-x64, зависит от исполняющей среды в образе)
# и упаковывает результат в архив. Архив распаковывается на сервере в каталог
# publish/ рядом с Dockerfile хоста, см. deploy/README.md.
#
# Использование: scripts/publish-host.sh [выходной архив]
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
ARCHIVE="${1:-$ROOT/out/runx-host.tar.gz}"
STAGE="$(mktemp -d)"

cd "$ROOT"
dotnet publish src/RunX.Host/RunX.Host.csproj \
    --configuration Release --runtime linux-x64 --self-contained false \
    -p:UseAppHost=false --nologo --output "$STAGE/publish"

mkdir -p "$(dirname "$ARCHIVE")"
tar -czf "$ARCHIVE" -C "$STAGE" publish
rm -rf "$STAGE"

echo "Готово: $ARCHIVE ($(du -h "$ARCHIVE" | cut -f1))"
