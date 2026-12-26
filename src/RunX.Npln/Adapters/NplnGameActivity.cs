using RunX.Admin.Domain;
using RunX.Admin.Ports;
using RunX.Npln.Domain.Sessions;
using RunX.Npln.Ports.Sessions;

namespace RunX.Npln.Adapters;

/// <summary>
/// Активность сервера NPLN для обзора панели и публичного статуса: открытые комнаты и заявки
/// в работе, общими числами и разбиением по конфигурациям. Читается одной операцией состояния
/// сессий, которая ничего не меняет и не порождает событий. В разбиение попадают только имена
/// конфигураций и числа: ники игроков и идентификаторы комнат остаются в состоянии.
/// Комната подбора, которая ещё не собралась, комнатой не считается: её игроки показаны как ищущие.
/// </summary>
public sealed class NplnGameActivity(INplnSessionStore sessions) : IGameActivity
{
    /// <inheritdoc />
    public Task<GameActivity> GetAsync(CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        cancellationToken.ThrowIfCancellationRequested();

        var update = sessions.Transact(state =>
        {
            var active = state.Rooms.All.Where(room => room.IsActive).ToArray();
            var rooms = active.Where(room => !room.IsPool || room.CompletedAt is not null).ToArray();
            return new GameActivity(
                active.Length,
                state.Matching.ActiveCount + state.Creation.PendingCount,
                Group(rooms, NplnRoomRules.ConfigName, room => room.Members.Count, (config, players) => new GameRoomGroup(config, players)),
                Group(state.Matching.Active, ticket => ticket.ConfigName, _ => 1, (config, tickets) => new GameSearchGroup(config, tickets)));
        });
        return Task.FromResult(update.Value);
    }

    // Комнаты (заявки) одной конфигурации собираются в одну запись; записи идут в порядке имён,
    // чтобы ответ агрегатов был предсказуемым.
    private static IReadOnlyList<TGroup> Group<TItem, TGroup>(
        IEnumerable<TItem> items,
        Func<TItem, string> config,
        Func<TItem, int> count,
        Func<string, int, TGroup> create) => items
        .GroupBy(config, StringComparer.Ordinal)
        .OrderBy(group => group.Key, StringComparer.Ordinal)
        .Select(group => create(group.Key, group.Sum(count)))
        .ToArray();
}
