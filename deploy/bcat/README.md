# Данные новостей для игр (BCAT): пустые списки

Два файла в msgpack, без подписи. RunX не раздаёт новости игр: их содержимое подписано ключом Nintendo.
Ответ «пустой список» говорит консоли, что скачивать нечего, и не содержит ни ключей, ни данных Nintendo.

| Файл | Запрос консоли | Поля |
|---|---|---|
| `list.msgpack` | `GET bcat-list-lp1.cdn.nintendo.net/api/nx/v1/list/<имя>` | `directories` (пустой массив), `required_application_version` (0) |
| `topics.msgpack` | `GET bcat-topics-lp1.cdn.nintendo.net/api/nx/v1/titles/<идентификатор>/topics` | `directories` (пустой массив), `na_required` (false), `service_status` (`in_service`), `test_distribution` (false), `topic_id` (пустая строка) |

Без такого ответа игра Splatoon 3 при входе в холл показывает `2122-2404` (26 декабря 2026: запрос списка получал 404).
Состав полей и вид документа взяты из измерений открытой реализации OpenPak (`nx-bcat/legacy.go` и журнал
фактов `nx-baas/docs/open-questions.md`, запись W1): модуль `bcat` разбирает эти поля из msgpack и не проверяет подпись списка.

Отдаёт обратный прокси (`deploy/Caddyfile`, каталог `/srv/bcat`), с `ETag` и ответом `304` на `If-None-Match`.
Это временное размещение: до публикации ответ переносится в `RunX.ConsoleServices` с тестами.
