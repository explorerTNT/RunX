using Nn.Npln.Common;
using Nn.Npln.Gamesync.V1;

namespace RunX.Npln.Domain.Sessions;

/// <summary>
/// Подключения к службе сессий и чтение документов. Открытый поток KeepUserSession и есть
/// присутствие игрока: закрытый поток означает уход, а ушедший хост удаляет комнату с собой.
/// </summary>
public sealed class NplnDocumentBook(NplnSessionState state)
{
    /// <summary>Подключение по токену сессии. Комната должна существовать, иначе токен просрочен вместе с ней.</summary>
    public (NplnRoom Room, NplnRoomConnection Connection) Connect(NplnSessionCredential credential, string? userSession)
    {
        var room = state.Rooms.Find(credential.GameSessionId)
            ?? throw new NplnSessionRefusal(NplnRefusal.Expired, "The game session has expired.", "GameSession", credential.GameSessionId);
        var userSessionId = credential.UserSessionId.Length > 0
            ? credential.UserSessionId
            : NplnSessionNames.IdIn(userSession, NplnSessionNames.UserSessions) ?? NplnSessionNames.NewId();

        // Повторный вход того же игрока в ту же комнату заменяет его прежнее подключение.
        foreach (var stale in room.Connections
            .Where(pair => pair.Key != userSessionId && pair.Value.UserName == credential.UserName)
            .Select(pair => pair.Key)
            .ToArray())
        {
            room.Connections.Remove(stale);
            Retire(room, stale);
        }

        var member = room.Seat(credential.UserName, null, userSessionId, state.Now);
        var rank = room.Connections.TryGetValue(userSessionId, out var prior)
            ? prior.Rank
            : room.Connections.Values.Select(connection => connection.Rank).DefaultIfEmpty(0).Max() + 1;
        var connection = new NplnRoomConnection(userSessionId, credential.UserName, rank, state.Now)
        {
            Team = member.Team,
            Attributes = member.Attributes,
        };
        room.Connections[userSessionId] = connection;
        state.Emit(NplnSessionEvent.Wake(room.Id));
        return (room, connection);
    }

    /// <summary>Поток закрылся: игрок ушёл, если только его место не занял более новый поток того же игрока.</summary>
    public void Disconnect(string roomId, string userSessionId, NplnRoomConnection owned)
    {
        var room = state.Rooms.Find(roomId);
        if (room is null || !room.Connections.TryGetValue(userSessionId, out var current) || !ReferenceEquals(current, owned))
        {
            return;
        }

        room.Connections.Remove(userSessionId);
        Retire(room, userSessionId);
        Leave(room, owned.UserName);
    }

    public MapValue Read(NplnRoom room, string reader, string name)
    {
        var named = NplnDocumentNames.SessionIdIn(name);
        var owner = named.Length > 0 && room.Connections.ContainsKey(named) ? named : reader;
        if (room.Documents.TryGetValue(name, out var stored))
        {
            if (NplnDocumentNames.IsStation(name))
            {
                return NplnDocumentFields.OverlayStation(room, owner, stored);
            }

            return NplnDocumentNames.IsRoom(name)
                ? NplnDocumentFields.RoomSettings(room, NplnDocumentNames.RoomPart(name), stored, state.Now) ?? stored
                : stored;
        }

        if (NplnDocumentNames.IsState(name))
        {
            return NplnDocumentFields.UserState(room.Connections.GetValueOrDefault(owner), owner);
        }

        if (NplnDocumentNames.IsStation(name))
        {
            return NplnDocumentFields.Station(room.Connections.GetValueOrDefault(owner));
        }

        if (NplnDocumentNames.IsMutable(name))
        {
            return NplnDocumentFields.MutableData(room);
        }

        return NplnDocumentNames.IsRoom(name)
            ? NplnDocumentFields.RoomSettings(room, NplnDocumentNames.RoomPart(name), null, state.Now) ?? Unknown()
            : Unknown();
    }

    /// <summary>Имена документов коллекции: сессии участников для __us и __pus плюс записанные напрямую.</summary>
    public List<string> Collection(NplnRoom room, string parent)
    {
        var collection = parent.TrimEnd('/');
        var names = new List<string>();
        if (collection.EndsWith("__us", StringComparison.Ordinal) || collection.EndsWith("__pus", StringComparison.Ordinal))
        {
            names.AddRange(room.Connections.Values
                .OrderBy(connection => connection.Rank)
                .Select(connection => collection + "/" + connection.UserSessionId));
        }

        var prefix = collection + "/";
        foreach (var name in room.Documents.Keys.Where(name => name.StartsWith(prefix, StringComparison.Ordinal)).OrderBy(name => name, StringComparer.Ordinal))
        {
            if (name[prefix.Length..].IndexOf('/') < 0 && !names.Contains(name))
            {
                names.Add(name);
            }
        }

        return names;
    }

    public IReadOnlyList<string> CollectionIds(NplnRoom room, string document)
    {
        var prefix = document.TrimEnd('/') + "/";
        return room.Documents.Keys
            .Where(name => name.StartsWith(prefix, StringComparison.Ordinal))
            .Select(name => name[prefix.Length..].Split('/')[0])
            .Where(id => id.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>Открытое подключение игрока к комнате: поток KeepUserSession открывается только на существующем подключении.</summary>
    public (NplnRoom Room, NplnRoomConnection Connection)? Connection(string roomId, string userSessionId)
    {
        var room = state.Rooms.Find(roomId);
        return room is not null && room.Connections.TryGetValue(userSessionId, out var connection) ? (room, connection) : null;
    }

    /// <summary>Текущие документы целей наблюдения для периодического обновления. null, если комнаты больше нет.</summary>
    public List<(string TargetId, string Name, MapValue Fields)>? Listing(
        string roomId,
        string reader,
        IReadOnlyList<(string Id, string Collection, IReadOnlyList<string> Documents)> targets)
    {
        var room = state.Rooms.Find(roomId);
        if (room is null)
        {
            return null;
        }

        var entries = new List<(string TargetId, string Name, MapValue Fields)>();
        foreach (var target in targets)
        {
            foreach (var name in target.Collection.Length > 0 ? Collection(room, target.Collection) : target.Documents)
            {
                entries.Add((target.Id, name, Read(room, reader, name)));
            }
        }

        return entries;
    }

    private static MapValue Unknown() => new() { Fields = { ["id"] = NplnValues.Text(string.Empty) } };

    private void Leave(NplnRoom room, string userName)
    {
        // Кто был хостом до ухода, тот его и уносит: после удаления участника первым станет другой.
        var closes = room.IsPool ? room.Members.Count <= 1 : room.IsHost(userName);
        room.RemoveMember(userName);
        if (closes)
        {
            state.RemoveRoom(room.Id);
            return;
        }

        state.Emit(NplnSessionEvent.Wake(room.Id));
    }

    /// <summary>Убирает документы сессии игрока и сообщает остальным об удалении его станции.</summary>
    private void Retire(NplnRoom room, string userSessionId)
    {
        foreach (var name in new[]
        {
            NplnDocumentNames.StateCollection + "/" + userSessionId,
            NplnDocumentNames.StationCollection + "/" + userSessionId,
            NplnDocumentNames.UserCollection + "/" + userSessionId,
        })
        {
            if (room.Documents.Remove(name) && NplnDocumentNames.IsStation(name))
            {
                state.Emit(NplnSessionEvent.Document(room.Id, name, DocumentChange.Types.DocumentChangeType.Deleted, null));
            }
        }
    }
}
