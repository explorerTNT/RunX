using RunX.Admin.Domain;
using RunX.Admin.Ports;

namespace RunX.Admin.Adapters;

/// <summary>
/// Состояние сервера для обзора из настоящих хранилищ: аккаунты RunX из Identity, профили консоли
/// из служб консоли, комнаты и заявки NPLN из состояния сессий. Устройства, сессии и билеты пока
/// считаются из временных хранилищ панели: их модули не подключены. Счётчики читаются при каждом
/// запросе; ошибка хранилища даёт нездоровое состояние, а не пустую страницу.
/// </summary>
public sealed class LiveServerStatus(
    IAccountStore accounts,
    IConsoleProfiles consoles,
    IGameActivity activity,
    IDeviceStore devices,
    ISessionStore sessions,
    DateTimeOffset startedAt,
    IAdminClock clock) : IServerStatus
{
    /// <summary>Описание хранилищ для обзора.</summary>
    public const string StorageDescription =
        "Аккаунты RunX и профили консоли: хранилища модулей (сейчас в памяти процесса). Устройства, сессии и билеты: временные хранилища панели.";

    /// <inheritdoc />
    public async Task<ServerStatus> GetStatusAsync(CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        try
        {
            var game = await activity.GetAsync(cancellationToken);
            var counters = new ServerCounters(
                await accounts.CountAsync(cancellationToken),
                await accounts.CountBlockedAsync(cancellationToken),
                await devices.CountAsync(cancellationToken),
                await devices.CountRevokedAsync(cancellationToken),
                await sessions.CountActiveAsync(SessionKind.Session, null, cancellationToken),
                await sessions.CountActiveAsync(SessionKind.Ticket, null, cancellationToken),
                game.ActiveRooms,
                await consoles.CountAsync(cancellationToken),
                await consoles.CountOnlineAsync(now, cancellationToken),
                game.MatchmakingTickets);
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
        typeof(LiveServerStatus).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
}
