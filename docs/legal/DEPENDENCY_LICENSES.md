# Сторонние зависимости и лицензии

Список всех пакетов NuGet, от которых зависит решение. Обновляется в том же pull request, что и изменение зависимостей. Данные сверены с метаданными пакетов (nuspec) 12 декабря 2026 года.

В модулях в `src/` внешних пакетов пока нет. Все перечисленные зависимости используются только в тестовых проектах.

## Прямые зависимости

Одинаковы для `RunX.UnitTests`, `RunX.IntegrationTests`, `RunX.ProtocolTests` и `RunX.SecurityTests`.

| Пакет | Версия | Лицензия | Назначение |
|---|---|---|---|
| xunit | 2.9.3 | Apache-2.0 | Тестовый фреймворк |
| xunit.runner.visualstudio | 3.1.4 | Apache-2.0 | Адаптер, через который `dotnet test` запускает тесты xUnit |
| Microsoft.NET.Test.Sdk | 17.14.1 | MIT | Инфраструктура запуска тестов |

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

Для `xunit.abstractions` в метаданных вместо выражения лицензии указана ссылка на `license.txt` проекта xUnit. Эта ссылка ведёт на лицензию Apache 2.0.

## Примечания

- Все перечисленные лицензии совместимы с GPL-3.0.
- Сама платформа .NET распространяется по лицензии MIT.
