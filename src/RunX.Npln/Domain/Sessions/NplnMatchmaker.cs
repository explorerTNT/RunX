using Nn.Npln.Common;
using Nn.Npln.Matchmaking.V1;

namespace RunX.Npln.Domain.Sessions;

/// <summary>
/// Публичный подбор. Билеты с одной конфигурацией и одним ключом очереди садятся в один пул,
/// пока в нём есть место для всей группы. Пул становится матчем только при полном составе:
/// тогда все ждущие билеты пула получают готовую сессию одновременно. У пула нет хоста:
/// он закрывается с последним участником.
/// </summary>
public sealed class NplnMatchmaker(NplnSessionState state)
{
    private readonly Dictionary<string, NplnMatchmakingTicket> _tickets = new(StringComparer.Ordinal);

    /// <summary>Билеты в работе: не завершены и отслеживаются открытым потоком. Для обзора панели и публичного статуса.</summary>
    public IEnumerable<NplnMatchmakingTicket> Active => _tickets.Values.Where(ticket => !ticket.IsTerminal && ticket.IsWaiting);

    /// <summary>Число билетов в работе. Для обзора панели.</summary>
    public int ActiveCount => Active.Count();

    public MatchmakingTicket Create(NplnCall call, CreateMatchmakingTicketRequest request)
    {
        var incoming = request.MatchmakingTicket ?? new MatchmakingTicket();
        var configName = NplnNames.LastSegment(incoming.MatchmakingConfig);
        if (configName.Length == 0)
        {
            throw new NplnSessionRefusal(NplnRefusal.InvalidArgument, "a ticket names a matchmaking config");
        }

        var party = NplnPartyRules.ForTicket(state.Tokens, call, incoming.UserDefinitions, request.UserDelegationTokens, state.Now);
        var ticket = new NplnMatchmakingTicket(
            call.TenantResourceName,
            party.Caller,
            configName,
            NplnMatchmakingConfigs.PoolKey(configName, party.Seats[0].Definition.Attributes),
            party.Seats.Select(seat => seat.Definition).ToArray(),
            state.Now);
        _tickets.Add(ticket.Id, ticket);
        return ticket.Describe(MatchmakingTicket.Types.State.Searching);
    }

    /// <summary>Начало отслеживания: группа садится в пул. Билет получает конечное состояние, если пул собрался прямо сейчас.</summary>
    public NplnMatchmakingTicket OpenTracking(string? name, string caller, IReadOnlyList<string> include, IEnumerable<string> jwt)
    {
        var ticket = Find(name);
        if (ticket.OwnerUserName != caller)
        {
            throw new NplnSessionRefusal(NplnRefusal.PermissionDenied, "not the caller's ticket", "MatchmakingTicket", ticket.Id);
        }

        if (ticket.IsTerminal)
        {
            return ticket;
        }

        ticket.Include = include;
        ticket.Recipients = [.. ticket.Users, .. NplnPartyRules.DelegatedTo(
            state.Tokens, jwt, caller, DelegationAction.AnyParticipation, state.Now, NplnNames.LastSegment(ticket.Tenant))];
        var room = Seat(ticket);
        ticket.Waiters++;
        ticket.Touch(state.Now);
        if (room.Members.Count >= room.MaxParticipants)
        {
            Complete(room);
        }

        return ticket;
    }

    /// <summary>Готовый билет: комната со всеми участниками и токены только своим.</summary>
    public MatchmakingTicket Result(string ticketId)
    {
        var ticket = _tickets.GetValueOrDefault(ticketId)
            ?? throw new NplnSessionRefusal(NplnRefusal.NotFound, "MatchmakingTicket is not found", "MatchmakingTicket", ticketId);
        var room = ticket.RoomId is null ? null : state.Rooms.Find(ticket.RoomId);
        if (ticket.State != MatchmakingTicket.Types.State.Succeeded || room is null || !room.IsActive)
        {
            if (ticket.State == MatchmakingTicket.Types.State.Succeeded)
            {
                ticket.Settle(MatchmakingTicket.Types.State.Failed, state.Now);
            }

            return ticket.Describe(ticket.State);
        }

        var result = ticket.Describe(MatchmakingTicket.Types.State.Succeeded);
        result.GameSession = NplnRoomViews.Describe(room, ticket.OwnerUserName);
        foreach (var member in room.Members)
        {
            var allowed = ticket.Recipients.Contains(member.UserName)
                && (ticket.Include.Count == 0 || NplnPartyRules.WantsToken(ticket.Include, member.UserName, ticket.OwnerUserName));
            result.MatchedUserSessions.Add(NplnRoomViews.Matched(room, member, allowed ? state.SessionToken(room, member) : null));
        }

        return result;
    }

    /// <summary>Поток отслеживания закрылся. Ждущая группа освобождает места, если никто из неё не подключился.</summary>
    public void Release(string ticketId)
    {
        var ticket = _tickets.GetValueOrDefault(ticketId);
        if (ticket is null)
        {
            return;
        }

        ticket.Waiters = Math.Max(0, ticket.Waiters - 1);
        if (!ticket.IsWaiting && !ticket.IsTerminal)
        {
            Vacate(ticket);
        }
    }

    /// <summary>Отмена билета его владельцем. false, если такого билета нет.</summary>
    public bool Cancel(string? name, string caller)
    {
        var id = NplnSessionNames.IdIn(name, NplnSessionNames.MatchmakingTickets)
            ?? throw new NplnSessionRefusal(NplnRefusal.InvalidArgument, "matchmaking ticket name is malformed", "MatchmakingTicket", name ?? string.Empty);
        var ticket = _tickets.GetValueOrDefault(id);
        if (ticket is null)
        {
            return false;
        }

        if (ticket.OwnerUserName != caller)
        {
            throw new NplnSessionRefusal(NplnRefusal.PermissionDenied, "not the caller's ticket", "MatchmakingTicket", ticket.Id);
        }

        if (ticket.IsTerminal)
        {
            return true;
        }

        ticket.Settle(MatchmakingTicket.Types.State.Cancelled, state.Now);
        Vacate(ticket);
        return true;
    }

    /// <summary>Билет ждал дольше предела: поиск прекращается без ошибки для игры.</summary>
    public void TimeOut(string ticketId)
    {
        var ticket = _tickets.GetValueOrDefault(ticketId);
        if (ticket is null || ticket.IsTerminal)
        {
            return;
        }

        ticket.Settle(MatchmakingTicket.Types.State.TimedOut, state.Now);
        Vacate(ticket);
    }

    /// <summary>Комната ушла: её ждущие билеты завершаются ошибкой.</summary>
    public void RoomRemoved(string roomId)
    {
        foreach (var ticket in _tickets.Values.Where(ticket => ticket.RoomId == roomId && !ticket.IsTerminal))
        {
            ticket.Settle(MatchmakingTicket.Types.State.Failed, state.Now);
        }
    }

    public Acceptance Accept(NplnCall call, CreateAcceptanceRequest request)
    {
        var incoming = request.Acceptance ?? new Acceptance();
        var tenant = call.TenantResourceName;
        var users = new List<string> { NplnSessionNames.User(tenant, call.UserName!) };
        users.AddRange(NplnPartyRules.DelegatedTo(
            state.Tokens, incoming.UserDelegationTokens, call.UserName!, DelegationAction.Acceptance, state.Now, NplnNames.LastSegment(tenant))
            .Select(name => NplnSessionNames.User(tenant, name)));
        return new Acceptance { Name = NplnSessionNames.Acceptance(tenant, NplnSessionNames.NewId()), Accepted = incoming.Accepted, Users = { users } };
    }

    public void Expire(DateTimeOffset now)
    {
        foreach (var ticket in _tickets.Values.Where(ticket => !ticket.IsWaiting && now - ticket.ChangedAt > state.Policy.TicketLifetime).ToArray())
        {
            _tickets.Remove(ticket.Id);
        }
    }

    private NplnMatchmakingTicket Find(string? name)
    {
        var id = NplnSessionNames.IdIn(name, NplnSessionNames.MatchmakingTickets)
            ?? throw new NplnSessionRefusal(NplnRefusal.InvalidArgument, "matchmaking ticket name is malformed", "MatchmakingTicket", name ?? string.Empty);
        return _tickets.GetValueOrDefault(id)
            ?? throw new NplnSessionRefusal(NplnRefusal.NotFound, "MatchmakingTicket is not found", "MatchmakingTicket", id);
    }

    /// <summary>Место группы: комната, где она уже сидит, иначе пул её ключа со свободными местами, иначе новый пул.</summary>
    private NplnRoom Seat(NplnMatchmakingTicket ticket)
    {
        var current = ticket.RoomId is null ? null : state.Rooms.Find(ticket.RoomId);
        if (current is not null && ticket.Users.All(current.HasMember))
        {
            return current;
        }

        var room = state.Rooms.Pools
            .Where(room => room.IsActive && room.PoolKey == ticket.PoolKey && room.CompletedAt is null && room.Vacancy >= ticket.Users.Count)
            .OrderBy(room => room.Vacancy)
            .FirstOrDefault() ?? OpenPool(ticket);
        foreach (var definition in ticket.Definitions)
        {
            room.Seat(NplnSessionNames.UserOf(definition.User), definition, NplnSessionNames.NewId(), state.Now);
        }

        ticket.RoomId = room.Id;
        state.Emit(NplnSessionEvent.Wake(room.Id));
        return room;
    }

    private NplnRoom OpenPool(NplnMatchmakingTicket ticket)
    {
        var implied = NplnMatchmakingConfigs.CapacityOf(ticket.ConfigName);
        var room = state.Rooms.Create(ticket.Tenant, ticket.PoolKey, ticket.ConfigName);
        room.MaxParticipants = implied > 0 ? implied : state.Policy.DefaultRoomCapacity;
        room.IsPublic = true;
        room.Properties = NplnRoomRules.InitialProperties(null, ticket.ConfigName);
        return room;
    }

    /// <summary>Полный пул: все его ждущие билеты получают состояние SUCCEEDED.</summary>
    private void Complete(NplnRoom room)
    {
        room.CompletedAt ??= state.Now;
        foreach (var ticket in _tickets.Values.Where(ticket => ticket.RoomId == room.Id && !ticket.IsTerminal))
        {
            ticket.Settle(MatchmakingTicket.Types.State.Succeeded, state.Now);
        }
    }

    private void Vacate(NplnMatchmakingTicket ticket)
    {
        var room = ticket.RoomId is null ? null : state.Rooms.Find(ticket.RoomId);
        if (room is null || room.CompletedAt is not null)
        {
            return;
        }

        foreach (var userName in ticket.Users.Where(userName => !room.IsConnected(userName)))
        {
            room.RemoveMember(userName);
        }

        // Билет больше не сидит в этом пуле: повторное отслеживание садит его заново.
        ticket.RoomId = null;
        if (room.Members.Count == 0)
        {
            state.RemoveRoom(room.Id);
        }
    }
}
