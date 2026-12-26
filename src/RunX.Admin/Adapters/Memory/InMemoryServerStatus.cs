using RunX.Admin.Domain;
using RunX.Admin.Ports;

namespace RunX.Admin.Adapters.Memory;

/// <summary>
/// ВРЕМЕННОЕ состояние сервера из временных хранилищ в памяти: работает в демо-режиме и пока
/// хост не подключил настоящие хранилища (<see cref="RunX.Admin.Adapters.LiveServerStatus"/>).
/// Счётчики считаются по хранилищам при каждом запросе.
/// </summary>
public sealed class InMemoryServerStatus(
    IAccountStore accounts,
    IDeviceStore devices,
    ISessionStore sessions,
    IRoomStore rooms,
    IConsoleProfiles consoles,
    DateTimeOffset startedAt,
    IAdminClock clock) : IServerStatus
{
    /// <summary>Описание временного хранилища для обзора.</summary>
    public const string StorageDescription = "В памяти процесса (временно, до готовности Identity и Devices)";

    /// <inheritdoc />
    public async Task<ServerStatus> GetStatusAsync(CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        try
        {
            var counters = new ServerCounters(
                await accounts.CountAsync(cancellationToken),
                await accounts.CountBlockedAsync(cancellationToken),
                await devices.CountAsync(cancellationToken),
                await devices.CountRevokedAsync(cancellationToken),
                await sessions.CountActiveAsync(SessionKind.Session, null, cancellationToken),
                await sessions.CountActiveAsync(SessionKind.Ticket, null, cancellationToken),
                await rooms.CountOpenAsync(cancellationToken),
                await consoles.CountAsync(cancellationToken),
                await consoles.CountOnlineAsync(now, cancellationToken),
                0);
            return new ServerStatus(true, PanelVersion, Environment.Version.ToString(), startedAt, now - startedAt, StorageDescription, counters);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            // Хранилище не ответило: обзор показывает нездоровое состояние, а не пустую страницу.
            return new ServerStatus(false, PanelVersion, Environment.Version.ToString(), startedAt, now - startedAt, StorageDescription, new ServerCounters(0, 0, 0, 0, 0, 0, 0, 0, 0, 0));
        }
    }

    /// <summary>Версия сборки панели в виде трёх чисел.</summary>
    public static string PanelVersion =>
        typeof(InMemoryServerStatus).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
}
