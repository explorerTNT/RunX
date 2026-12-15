namespace RunX.Admin.Domain;

/// <summary>
/// Состояние сервера для обзора: здоровье, версия, время работы и счётчики.
/// </summary>
/// <param name="IsHealthy">Отвечает ли сервер и доступны ли хранилища.</param>
/// <param name="Version">Версия панели администрирования.</param>
/// <param name="RuntimeVersion">Версия среды выполнения .NET.</param>
/// <param name="StartedAt">Время запуска процесса (UTC).</param>
/// <param name="Uptime">Время работы процесса.</param>
/// <param name="Storage">Описание хранилища: где сейчас лежат данные.</param>
/// <param name="Counters">Счётчики.</param>
public sealed record ServerStatus(
    bool IsHealthy,
    string Version,
    string RuntimeVersion,
    DateTimeOffset StartedAt,
    TimeSpan Uptime,
    string Storage,
    ServerCounters Counters);
