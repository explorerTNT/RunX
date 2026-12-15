using RunX.Admin.Domain;

namespace RunX.Admin;

/// <summary>Тело ответа <c>GET /admin/api/status</c>.</summary>
/// <param name="IsHealthy">Сервер здоров и хранилища отвечают.</param>
/// <param name="Version">Версия панели.</param>
/// <param name="RuntimeVersion">Версия среды .NET.</param>
/// <param name="StartedAt">Время запуска (UTC).</param>
/// <param name="UptimeSeconds">Время работы в секундах.</param>
/// <param name="Storage">Описание хранилища.</param>
/// <param name="Counters">Счётчики.</param>
public sealed record AdminStatusResponse(
    bool IsHealthy,
    string Version,
    string RuntimeVersion,
    DateTimeOffset StartedAt,
    long UptimeSeconds,
    string Storage,
    AdminCountersResponse Counters)
{
    /// <summary>Собирает ответ из состояния сервера.</summary>
    public static AdminStatusResponse From(ServerStatus status)
    {
        ArgumentNullException.ThrowIfNull(status);
        return new AdminStatusResponse(
            status.IsHealthy,
            status.Version,
            status.RuntimeVersion,
            status.StartedAt,
            (long)Math.Max(0, status.Uptime.TotalSeconds),
            status.Storage,
            AdminCountersResponse.From(status.Counters));
    }
}
