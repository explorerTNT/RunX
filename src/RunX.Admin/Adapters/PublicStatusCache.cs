using RunX.Admin.Domain;
using RunX.Admin.Ports;

namespace RunX.Admin.Adapters;

/// <summary>
/// Агрегаты публичного статуса с кешем в памяти: аккаунты RunX считаются из хранилища аккаунтов
/// панели, консоли по профилям консолей (в сети: обращение за две минуты, как на странице
/// «Консоли»), комнаты и заявки приходят из активности игры уже разбитыми по конфигурациям.
/// Данные пересчитываются не чаще раза в <see cref="Lifetime"/>: общий кеш на всех посетителей,
/// поэтому нагрузка на хранилища не растёт с числом посетителей сайта.
/// </summary>
public sealed class PublicStatusCache(
    IAccountStore accounts,
    IConsoleProfiles consoles,
    IGameActivity activity,
    IAdminClock clock) : IPublicStatus
{
    /// <summary>Минимальный интервал между пересчётами агрегатов.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(5);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private volatile PublicStatusResponse? _cached;

    /// <inheritdoc />
    public async Task<PublicStatusResponse> GetAsync(CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(consoles);
        ArgumentNullException.ThrowIfNull(activity);
        ArgumentNullException.ThrowIfNull(clock);

        // Свежий ответ отдаётся без блокировки: параллельные запросы читают одну ссылку.
        if (_cached is { } fresh && clock.UtcNow.ToUniversalTime() - fresh.UpdatedAt < Lifetime)
        {
            return fresh;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            // Пока ждали, другой запрос мог пересчитать данные.
            if (_cached is { } current && clock.UtcNow.ToUniversalTime() - current.UpdatedAt < Lifetime)
            {
                return current;
            }

            var response = await ReadAsync(cancellationToken);
            _cached = response;
            return response;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<PublicStatusResponse> ReadAsync(CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var game = await activity.GetAsync(cancellationToken);
        return new PublicStatusResponse(
            now.UtcDateTime,
            await accounts.CountAsync(cancellationToken),
            await consoles.CountOnlineAsync(now, cancellationToken),
            await consoles.CountAsync(cancellationToken),
            game.Rooms,
            game.Searching);
    }
}
