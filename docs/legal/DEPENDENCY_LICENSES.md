# Сторонние зависимости и лицензии

Список всех пакетов NuGet, от которых зависит решение. Обновляется в том же pull request, что и изменение зависимостей. Данные сверены с метаданными пакетов (nuspec) 12 декабря 2026 года.

В модулях в `src/` внешние пакеты есть только у `RunX.Npln` (gRPC и protobuf). Остальные перечисленные зависимости используются в тестовых проектах.

## Прямые зависимости

Одинаковы для `RunX.UnitTests`, `RunX.IntegrationTests`, `RunX.ProtocolTests` и `RunX.SecurityTests`.

| Пакет | Версия | Лицензия | Назначение |
|---|---|---|---|
| xunit | 2.9.3 | Apache-2.0 | Тестовый фреймворк |
| xunit.runner.visualstudio | 3.1.4 | Apache-2.0 | Адаптер, через который `dotnet test` запускает тесты xUnit |
| Microsoft.NET.Test.Sdk | 17.14.1 | MIT | Инфраструктура запуска тестов |
| Google.Protobuf | 3.37.1 | BSD-3-Clause | Сообщения протокола NPLN (`RunX.Npln`) |
| Grpc.AspNetCore.Server | 2.85.0 | Apache-2.0 | Сервер gRPC внутри веб-хоста (`RunX.Npln`) |
| Grpc.Tools | 2.86.0 | Apache-2.0 | Генерация заглушек gRPC из схемы при сборке; содержит protoc (BSD-3-Clause) |
| Grpc.Net.Client | 2.85.0 | Apache-2.0 | Клиент gRPC в тестах `RunX.NplnTests`, изображает консоль |

## Транзитивные зависимости

| Пакет | Версия | Лицензия |
|---|---|---|
| Microsoft.CodeCoverage | 17.14.1 | MIT |
| Microsoft.TestPlatform.ObjectModel | 17.14.1 | MIT |
| Microsoft.TestPlatform.TestHost | 17.14.1 | MIT |
| Newtonsoft.Json | 13.0.3 | MIT |
| xunit.abstractions | 2.0.3 | Apache-2.0 |
| xunit.analyzers | 1.18.0 | Apache-2.0 |
| xunit.assert | 2.9.3 | Apache-2.0 |
| xunit.core | 2.9.3 | Apache-2.0 |
| xunit.extensibility.core | 2.9.3 | Apache-2.0 |
| xunit.extensibility.execution | 2.9.3 | Apache-2.0 |
| Grpc.Core.Api | 2.85.0 | Apache-2.0 |
| Grpc.Net.Common | 2.85.0 | Apache-2.0 |

Для `xunit.abstractions` в метаданных вместо выражения лицензии указана ссылка на `license.txt` проекта xUnit. Эта ссылка ведёт на лицензию Apache 2.0.

## Примечания

- Все перечисленные лицензии совместимы с GPL-3.0.
- Сама платформа .NET распространяется по лицензии MIT.
