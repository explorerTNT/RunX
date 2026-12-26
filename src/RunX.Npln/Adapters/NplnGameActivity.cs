using RunX.Admin.Domain;
using RunX.Admin.Ports;
using RunX.Npln.Ports.Sessions;

namespace RunX.Npln.Adapters;

/// <summary>
/// Активность сервера NPLN для обзора панели: открытые комнаты и заявки в работе. Читается
/// одной операцией состояния сессий, которая ничего не меняет и не порождает событий.
/// </summary>
public sealed class NplnGameActivity(INplnSessionStore sessions) : IGameActivity
{
    /// <inheritdoc />
    public Task<GameActivity> GetAsync(CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        cancellationToken.ThrowIfCancellationRequested();

        var update = sessions.Transact(state => new GameActivity(
            state.Rooms.All.Count(room => room.IsActive),
            state.Matching.ActiveCount + state.Creation.PendingCount));
        return Task.FromResult(update.Value);
    }
}
