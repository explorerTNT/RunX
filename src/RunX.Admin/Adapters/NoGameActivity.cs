using RunX.Admin.Domain;
using RunX.Admin.Ports;

namespace RunX.Admin.Adapters;

/// <summary>
/// Активность игры без сервера NPLN: комнаты и заявки не считаются, обзор показывает нули
/// и пустые разбиения. Работает, пока хост не подключил адаптер сервера NPLN.
/// </summary>
public sealed class NoGameActivity : IGameActivity
{
    /// <inheritdoc />
    public Task<GameActivity> GetAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(new GameActivity(0, 0, [], []));
    }
}
