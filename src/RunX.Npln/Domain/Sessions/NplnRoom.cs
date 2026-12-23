using Nn.Npln.Common;
using Nn.Npln.Matchmaking.V1;

namespace RunX.Npln.Domain.Sessions;

/// <summary>
/// Комната: сессия игры, которую хост создал сам или которую собрал подбор. Адрес и порт в комнате
/// либо взяты из настроек сервера RunX, либо опубликованы хостом через SyncGameSession: сервер
/// их не придумывает. Комната с хостом живёт, пока хост синхронизируется; комната подбора
/// (пул) закрывается с последним участником.
/// </summary>
public sealed class NplnRoom
{
    public NplnRoom(string tenant, string id, string? poolKey, string configName, DateTimeOffset now)
    {
        Tenant = tenant;
        Id = id;
        PoolKey = poolKey;
        ConfigName = configName;
        CreatedAt = now;
        HostLastSyncAt = now;
    }

    public string Tenant { get; }

    public string TenantId => NplnNames.LastSegment(Tenant);

    public string Id { get; }

    public string Name => NplnSessionNames.GameSession(Tenant, Id);

    /// <summary>Ключ пула подбора. null у комнаты с хостом.</summary>
    public string? PoolKey { get; }

    public bool IsPool => PoolKey is not null;

    /// <summary>Последний сегмент конфигурации подбора; пусто, если комната создана без неё.</summary>
    public string ConfigName { get; set; }

    public int MaxParticipants { get; set; }

    public bool CanParticipate { get; set; } = true;

    public bool IsPublic { get; set; }

    public string Password { get; set; } = string.Empty;

    public GameSession.Types.State State { get; set; } = GameSession.Types.State.Active;

    /// <summary>Адрес, по которому игра подключается к службе сессий.</summary>
    public string Host { get; set; } = string.Empty;

    public int Port { get; set; }

    public DateTimeOffset CreatedAt { get; }

    /// <summary>Последний SyncGameSession хоста: комната живёт, пока хост синхронизируется.</summary>
    public DateTimeOffset HostLastSyncAt { get; set; }

    /// <summary>Момент, когда пул подбора собрался полностью.</summary>
    public DateTimeOffset? CompletedAt { get; set; }

    /// <summary>Свойства комнаты. Не меняются на месте: изменение строит новую карту.</summary>
    public MapValue Properties { get; set; } = new();

    /// <summary>Участники в порядке прихода. Первый участник комнаты с хостом и есть хост.</summary>
    public List<NplnRoomMember> Members { get; } = [];

    /// <summary>Открытые подключения к службе сессий по идентификатору сессии пользователя.</summary>
    public Dictionary<string, NplnRoomConnection> Connections { get; } = new(StringComparer.Ordinal);

    /// <summary>Документы игры и службы по полному имени. Значения не меняются после публикации.</summary>
    public Dictionary<string, MapValue> Documents { get; } = new(StringComparer.Ordinal);

    public string? HostUserId => IsPool || Members.Count == 0 ? null : Members[0].UserName;

    public bool IsHost(string userName) => HostUserId == userName;

    public bool HasMember(string userName) => Member(userName) is not null;

    public NplnRoomMember? Member(string userName) => Members.FirstOrDefault(member => member.UserName == userName);

    public NplnRoomMember? MemberBySession(string userSessionId) =>
        Members.FirstOrDefault(member => member.UserSessionId == userSessionId);

    /// <summary>
    /// Тот, кому разрешено менять чужие документы станций и форму комнаты в службе сессий:
    /// первый участник, а пока его нет, старший по рангу подключённый игрок.
    /// </summary>
    public string? WriterHost => HostUserId
        ?? Connections.Values.OrderBy(connection => connection.Rank).Select(connection => connection.UserName).FirstOrDefault();

    public int Vacancy => Math.Max(0, MaxParticipants - Members.Count);

    public bool IsActive => State == GameSession.Types.State.Active;

    public bool IsConnected(string userName) => Connections.Values.Any(connection => connection.UserName == userName);

    /// <summary>Место игрока: новый участник или повторный вход с новой сессией пользователя.</summary>
    public NplnRoomMember Seat(string userName, UserDefinition? definition, string userSessionId, DateTimeOffset now)
    {
        var existing = Member(userName);
        if (existing is not null)
        {
            existing.Reenter(userSessionId, definition, now);
            return existing;
        }

        var member = new NplnRoomMember(userSessionId, userName, definition, now);
        Members.Add(member);
        return member;
    }

    public bool RemoveMember(string userName)
    {
        var member = Member(userName);
        return member is not null && Members.Remove(member);
    }
}
