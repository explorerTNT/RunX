using RunX.Npln.Ports.Sessions;

namespace RunX.Npln.Domain.Sessions;

/// <summary>
/// Всё состояние комнат и подбора на время проверки консоли. Экземпляр один и живёт в хранилище
/// за портом; доступ к нему идёт строго по одному, и хранилище отмечает начало каждой операции,
/// чтобы время было общим на всю операцию.
/// </summary>
public sealed class NplnSessionState
{
    private readonly TimeProvider _clock;
    private readonly List<NplnSessionEvent> _events = [];

    public NplnSessionState(TimeProvider clock, NplnSessionTokenIssuer tokens, NplnSessionPolicy policy)
    {
        _clock = clock;
        Now = clock.GetUtcNow();
        Policy = policy;
        Tokens = tokens;
        Rooms = new NplnRoomBook(this);
        Creation = new NplnCreationTickets(this);
        Matching = new NplnMatchmaker(this);
        Documents = new NplnDocumentBook(this);
    }

    /// <summary>Время операции: одно с начала до конца.</summary>
    public DateTimeOffset Now { get; private set; }

    public NplnSessionPolicy Policy { get; }

    public NplnSessionTokenIssuer Tokens { get; }

    public NplnRoomBook Rooms { get; }

    public NplnCreationTickets Creation { get; }

    public NplnMatchmaker Matching { get; }

    public NplnDocumentBook Documents { get; }

    /// <summary>Начало операции: фиксирует время.</summary>
    public void Begin() => Now = _clock.GetUtcNow();

    public void Emit(NplnSessionEvent item) => _events.Add(item);

    /// <summary>Забирает события, накопленные операцией.</summary>
    public IReadOnlyList<NplnSessionEvent> Drain()
    {
        var events = _events.ToArray();
        _events.Clear();
        return events;
    }

    /// <summary>Токен сессии участника: им игра подключается к службе сессий.</summary>
    public string SessionToken(NplnRoom room, NplnRoomMember member) => Tokens.Issue(
        NplnSessionCredential.Issue(
            Now, Policy.SessionTokenLifetime, room.TenantId, room.Id, member.UserSessionId, member.UserName, member.Team, member.Attributes, member.Latency));

    /// <summary>Токен сессии по открытому подключению.</summary>
    public string SessionToken(NplnRoom room, NplnRoomConnection connection, string userSessionId) => Tokens.Issue(
        NplnSessionCredential.Issue(
            Now, Policy.SessionTokenLifetime, room.TenantId, room.Id, userSessionId, connection.UserName, connection.Team, connection.Attributes, null));

    /// <summary>Удаляет комнату с билетами, которые на неё ссылаются.</summary>
    public bool RemoveRoom(string roomId)
    {
        if (!Rooms.Remove(roomId))
        {
            return false;
        }

        Creation.RoomRemoved(roomId);
        Matching.RoomRemoved(roomId);
        Emit(NplnSessionEvent.Removed(roomId));
        return true;
    }

    /// <summary>
    /// Убирает то, что умерло само: комнату, которую хост перестал синхронизировать, пустой пул
    /// и участников собранного пула, которые так и не подключились. Возвращает число удалённых комнат.
    /// </summary>
    public int Expire()
    {
        var now = Now;
        var removed = 0;
        foreach (var room in Rooms.All.ToArray())
        {
            if (!room.IsPool)
            {
                if (now - room.HostLastSyncAt > Policy.RoomLifetime && RemoveRoom(room.Id))
                {
                    removed++;
                }

                continue;
            }

            if (room.CompletedAt is { } completed)
            {
                foreach (var member in room.Members
                    .Where(member => !room.IsConnected(member.UserName))
                    .Where(member => now - (member.JoinedAt > completed ? member.JoinedAt : completed) > Policy.RoomLifetime)
                    .ToArray())
                {
                    room.RemoveMember(member.UserName);
                }
            }

            if (room.Members.Count == 0 && RemoveRoom(room.Id))
            {
                removed++;
            }
        }

        Rooms.ForgetOld(now - Policy.TombstoneLifetime);
        Matching.Expire(now);
        Creation.Expire(now);
        return removed;
    }
}
