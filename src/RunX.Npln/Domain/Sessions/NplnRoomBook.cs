using System.Security.Cryptography;
using Google.Protobuf.WellKnownTypes;
using Nn.Npln.Common;
using Nn.Npln.Matchmaking.V1;

namespace RunX.Npln.Domain.Sessions;

/// <summary>
/// Комнаты: создание, вход, синхронизация хоста, поиск, коды комнат и токены участников.
/// Форму комнаты с хостом меняет только её хост через SyncGameSession; удалённая комната
/// отличается от никогда не существовавшей, чтобы игра получала Aborted, а не NotFound.
/// </summary>
public sealed class NplnRoomBook(NplnSessionState state)
{
    private const string CodeLetters = "ABCDEFGHJKLMNPQRSTUVWXY";
    private const int CodeLength = 6;

    private readonly Dictionary<string, NplnRoom> _rooms = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DateTimeOffset> _removed = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (string RoomId, DateTimeOffset ExpiresAt)> _aliases = new(StringComparer.Ordinal);

    public IEnumerable<NplnRoom> All => _rooms.Values;

    public IEnumerable<NplnRoom> Pools => _rooms.Values.Where(room => room.IsPool);

    public NplnRoom? Find(string? id) => !string.IsNullOrEmpty(id) && _rooms.TryGetValue(id, out var room) ? room : null;

    /// <summary>Комната по имени из запроса.</summary>
    public NplnRoom Require(string? name)
    {
        var id = NplnSessionNames.IdIn(name, NplnSessionNames.GameSessions)
            ?? throw new NplnSessionRefusal(NplnRefusal.InvalidArgument, "game session name is malformed", "GameSession", name ?? string.Empty);
        return Find(id) ?? throw Missing(id);
    }

    public NplnRoom Create(string tenant, string? poolKey, string configName)
    {
        var room = new NplnRoom(tenant, NplnSessionNames.NewId(), poolKey, configName, state.Now)
        {
            Host = state.Policy.SessionHost,
            Port = state.Policy.SessionPort,
        };
        _rooms.Add(room.Id, room);
        return room;
    }

    /// <summary>Удаляет комнату и её коды. Вызывается только через состояние.</summary>
    public bool Remove(string id)
    {
        if (!_rooms.Remove(id))
        {
            return false;
        }

        _removed[id] = state.Now;
        foreach (var code in _aliases.Where(pair => pair.Value.RoomId == id).Select(pair => pair.Key).ToArray())
        {
            _aliases.Remove(code);
        }

        return true;
    }

    public void ForgetOld(DateTimeOffset before)
    {
        foreach (var id in _removed.Where(pair => pair.Value < before).Select(pair => pair.Key).ToArray())
        {
            _removed.Remove(id);
        }

        foreach (var code in _aliases.Where(pair => pair.Value.ExpiresAt < before).Select(pair => pair.Key).ToArray())
        {
            _aliases.Remove(code);
        }
    }

    /// <summary>Вход в комнату. Комната подбора принимает по имени только своего участника.</summary>
    public NplnJoinResult Join(string? name, string? password, NplnParty party)
    {
        var room = Require(name);
        var newcomers = party.Seats.Where(seat => !room.HasMember(seat.UserName)).ToList();
        if (room.IsPool && newcomers.Count > 0)
        {
            throw Missing(room.Id);
        }

        if (newcomers.Count > 0 && (!room.IsActive || !room.CanParticipate))
        {
            throw new NplnSessionRefusal(NplnRefusal.Closed, "The game session is closed to new participants.", "GameSession", room.Id);
        }

        if (room.Password.Length > 0 && !string.Equals(password ?? string.Empty, room.Password, StringComparison.Ordinal))
        {
            throw new NplnSessionRefusal(NplnRefusal.WrongPassword, "The game session password is wrong.", "GameSession", room.Id);
        }

        if (newcomers.Count > 0 && room.Vacancy < newcomers.Count)
        {
            throw new NplnSessionRefusal(NplnRefusal.Full, "The game session is full.", "GameSession", room.Id);
        }

        var joined = new List<NplnRoomMember>(party.Seats.Count);
        foreach (var seat in party.Seats)
        {
            joined.Add(room.Seat(seat.UserName, seat.Definition, NplnSessionNames.NewId(), state.Now));
        }

        state.Emit(NplnSessionEvent.Wake(room.Id));
        return new NplnJoinResult(room, joined);
    }

    /// <summary>
    /// SyncGameSession участника. Хост публикует этим вызовом адрес, лимит, доступность и свойства
    /// комнаты; синхронизация присоединившегося лишь обновляет его активность.
    /// </summary>
    public IReadOnlyList<UserSession> Sync(string? name, string caller, GameSession? patch, bool keepAliveOnly)
    {
        var room = Require(name);
        if (!room.HasMember(caller))
        {
            throw new NplnSessionRefusal(NplnRefusal.PermissionDenied, "only a member of the game session syncs it", "GameSession", room.Id);
        }

        room.Member(caller)!.LastSeenAt = state.Now;
        if (room.IsHost(caller))
        {
            room.HostLastSyncAt = state.Now;
            if (!keepAliveOnly && patch is not null)
            {
                ApplyHostSync(room, patch);
            }
        }

        state.Emit(NplnSessionEvent.Wake(room.Id));
        return room.Members.Select(member => NplnRoomViews.Describe(room, member)).ToArray();
    }

    private static void ApplyHostSync(NplnRoom room, GameSession patch)
    {
        if (patch.Properties is not null)
        {
            room.Properties = NplnRoomRules.PropertiesAfterSync(room.Properties, patch.Properties);
        }

        if (patch.MaxParticipantCount > 0)
        {
            room.MaxParticipants = patch.MaxParticipantCount;
        }

        room.IsPublic = patch.IsPublic;
        room.Password = patch.Password;
        room.CanParticipate = patch.CanParticipate;
        if (patch.State != GameSession.Types.State.Unspecified)
        {
            room.State = patch.State;
        }

        if (patch.Host.Length > 0)
        {
            room.Host = patch.Host;
        }

        if (patch.Port > 0)
        {
            room.Port = patch.Port;
        }
    }

    /// <summary>Открытый поиск видит только публичные доступные комнаты; поиск по игрокам видит их комнаты.</summary>
    public QueryGameSessionsResponse Query(QueryGameSessionsRequest request, HashSet<string>? wanted, string? viewer)
    {
        var response = new QueryGameSessionsResponse();
        foreach (var room in All.Where(room => !room.IsPool && room.IsActive).OrderBy(room => room.CreatedAt))
        {
            var visible = wanted is not null
                ? room.Members.Any(member => wanted.Contains(member.UserName))
                : room.IsPublic && room.CanParticipate;
            if (!visible
                || (request.MinVacancyCount > 0 && room.Vacancy < request.MinVacancyCount)
                || !NplnPropertyMatch.Matches(room.Properties, request.Properties))
            {
                continue;
            }

            response.GameSessions.Add(NplnRoomViews.Describe(room, viewer));
            if (request.PageSize > 0 && response.GameSessions.Count >= request.PageSize)
            {
                break;
            }
        }

        return response;
    }

    /// <summary>Код комнаты выпускает хост, а в комнате подбора любой её участник.</summary>
    public GameSessionShortAlias CreateAlias(string? gameSession, string caller)
    {
        var room = Require(gameSession);
        if (room.IsPool ? !room.HasMember(caller) : !room.IsHost(caller))
        {
            throw new NplnSessionRefusal(
                NplnRefusal.PermissionDenied,
                room.IsPool ? "only a member of the game session creates a short alias" : "only the host creates a short alias",
                "GameSession",
                room.Id);
        }

        string code;
        do
        {
            code = RandomNumberGenerator.GetString(CodeLetters, CodeLength);
        }
        while (_aliases.TryGetValue(code, out var taken) && taken.ExpiresAt > state.Now);
        var expires = state.Now.Add(state.Policy.AliasLifetime);
        _aliases[code] = (room.Id, expires);
        room.Properties = NplnValues.Merge(room.Properties, new MapValue { Fields = { [NplnRoomRules.AliasSuffix] = NplnValues.Text(code) } });
        state.Emit(NplnSessionEvent.Wake(room.Id));
        return new GameSessionShortAlias
        {
            Name = NplnSessionNames.ShortAlias(room.Tenant, code),
            GameSession = room.Name,
            ExpireTime = Timestamp.FromDateTimeOffset(expires),
        };
    }

    /// <summary>Код комнаты по имени, в любом регистре.</summary>
    public GameSessionShortAlias ResolveAlias(string? name)
    {
        var code = (NplnSessionNames.IdIn(name, NplnSessionNames.ShortAliases) ?? string.Empty).ToUpperInvariant();
        if (code.Length > 0 && _aliases.TryGetValue(code, out var alias))
        {
            var room = Find(alias.RoomId);
            if (room is not null && alias.ExpiresAt > state.Now)
            {
                return new GameSessionShortAlias
                {
                    Name = NplnSessionNames.ShortAlias(room.Tenant, code),
                    GameSession = room.Name,
                    ExpireTime = Timestamp.FromDateTimeOffset(alias.ExpiresAt),
                };
            }

            _aliases.Remove(code);
        }

        throw new NplnSessionRefusal(NplnRefusal.NotFound, "GameSessionShortAlias is not found", "GameSessionShortAlias", name ?? string.Empty);
    }

    /// <summary>
    /// Токены участников комнаты. За себя игра получает токен всегда, за другого игрока только
    /// по его токену делегирования.
    /// </summary>
    public IssueMatchmakingIdTokenResponse IssueIdTokens(IssueMatchmakingIdTokenRequest request, NplnCall call)
    {
        var room = Require(request.GameSession);
        if (!room.IsActive)
        {
            throw Missing(room.Id);
        }

        var caller = call.UserName!;
        var delegated = NplnPartyRules.DelegatedTo(
            state.Tokens, request.UserDelegationTokens, caller, DelegationAction.AnyParticipation, state.Now, room.TenantId);
        var response = new IssueMatchmakingIdTokenResponse { GameSession = NplnRoomViews.Describe(room, caller) };
        var wanted = request.Users.Count == 0 ? [NplnSessionNames.User(room.Tenant, caller)] : request.Users;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var wantedUser in wanted)
        {
            var userName = NplnSessionNames.UserOf(wantedUser);
            if (userName.Length == 0)
            {
                userName = caller;
            }

            if (!seen.Add(userName))
            {
                continue;
            }

            if (userName != caller && !delegated.Contains(userName))
            {
                throw new NplnSessionRefusal(NplnRefusal.PermissionDenied, "missing valid user delegation token for requested user", "UserSession", userName);
            }

            var member = room.Member(userName)
                ?? throw new NplnSessionRefusal(NplnRefusal.NotFound, "user session is not found in the game session", "UserSession", userName);
            var token = request.IncludeIdTokenUsers.Count == 0 || NplnPartyRules.WantsToken(request.IncludeIdTokenUsers, userName, caller)
                ? state.SessionToken(room, member)
                : null;
            response.MatchedUserSessions.Add(NplnRoomViews.Matched(room, member, token));
        }

        return response;
    }

    private NplnSessionRefusal Missing(string id) => _removed.ContainsKey(id)
        ? new NplnSessionRefusal(NplnRefusal.Expired, "The game session has expired.", "GameSession", id)
        : new NplnSessionRefusal(NplnRefusal.NotFound, "GameSession is not found", "GameSession", id);
}
