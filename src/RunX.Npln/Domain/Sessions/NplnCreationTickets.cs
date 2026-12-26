using Nn.Npln.Matchmaking.V1;

namespace RunX.Npln.Domain.Sessions;

/// <summary>Билеты создания комнаты: создание, отслеживание и отмена. Билет принадлежит создавшему его игроку.</summary>
public sealed class NplnCreationTickets(NplnSessionState state)
{
    private readonly Dictionary<string, NplnCreationTicket> _tickets = new(StringComparer.Ordinal);

    /// <summary>Билеты, ожидающие перехода из PENDING: комната создаётся. Для обзора панели.</summary>
    public int PendingCount => _tickets.Values.Count(ticket => ticket.State == GameSessionCreationTicket.Types.State.Pending);

    /// <summary>
    /// Новая комната с хостом. Ответ PENDING уже несёт запрошенные свойства комнаты, а конфигурация
    /// возвращается полным именем под настоящим тенантом. Адрес комнаты берётся из настроек сервера
    /// RunX и не выдумывается.
    /// </summary>
    public GameSessionCreationTicket Begin(NplnCall call, CreateGameSessionCreationTicketRequest request)
    {
        var incoming = request.GameSessionCreationTicket ?? new GameSessionCreationTicket();
        var asked = incoming.GameSession ?? new GameSession();
        var configName = NplnNames.LastSegment(incoming.MatchmakingConfig);
        var implied = NplnMatchmakingConfigs.CapacityOf(configName);

        var room = state.Rooms.Create(call.TenantResourceName, null, configName);
        room.MaxParticipants = asked.MaxParticipantCount > 0 ? asked.MaxParticipantCount : implied > 0 ? implied : state.Policy.DefaultRoomCapacity;
        room.IsPublic = asked.IsPublic || configName.Length == 0 || !NplnMatchmakingConfigs.IsInvitationOnly(configName);
        room.Password = asked.Password;
        room.Properties = NplnRoomRules.InitialProperties(asked.Properties, configName);

        var caller = call.UserName!;
        var definition = NplnRoomViews.Definition(call.TenantResourceName, caller, incoming.UserDefinitions.FirstOrDefault());
        room.Seat(caller, definition, NplnSessionNames.NewId(), state.Now);
        var ticket = new NplnCreationTicket(call.TenantResourceName, caller, configName, [definition], asked.Properties, room.Id, state.Now);
        _tickets.Add(ticket.Id, ticket);
        state.Emit(NplnSessionEvent.Wake(room.Id));
        return ticket.Describe(GameSessionCreationTicket.Types.State.Pending);
    }

    /// <summary>Билет для отслеживания. null, если такого билета нет: поток отвечает FAILED.</summary>
    public NplnCreationTicket? OpenTracking(string? name, string caller)
    {
        var ticket = Find(name);
        if (ticket is not null && ticket.OwnerUserName != caller)
        {
            throw new NplnSessionRefusal(NplnRefusal.PermissionDenied, "not the caller's ticket", "GameSessionCreationTicket", ticket.Id);
        }

        return ticket;
    }

    /// <summary>Завершает отслеживание: PENDING переходит в SUCCEEDED, отменённый или потерявший комнату билет в CANCELLED и FAILED.</summary>
    public GameSessionCreationTicket FinishTracking(string ticketId)
    {
        var ticket = _tickets.GetValueOrDefault(ticketId)
            ?? throw new NplnSessionRefusal(NplnRefusal.NotFound, "GameSessionCreationTicket is not found", "GameSessionCreationTicket", ticketId);
        var room = state.Rooms.Find(ticket.RoomId);
        if (ticket.State == GameSessionCreationTicket.Types.State.Pending)
        {
            if (room is null)
            {
                // Комната ушла, пока билет ждал отслеживания: поток отвечает FAILED.
                ticket.MoveTo(GameSessionCreationTicket.Types.State.Failed, state.Now);
                return ticket.Describe(GameSessionCreationTicket.Types.State.Failed);
            }

            ticket.MoveTo(GameSessionCreationTicket.Types.State.Succeeded, state.Now);
        }

        if (ticket.State != GameSessionCreationTicket.Types.State.Succeeded || room is null)
        {
            return ticket.Describe(ticket.State);
        }

        var host = room.Member(ticket.OwnerUserName)!;
        return ticket.Succeeded(NplnRoomViews.Describe(room, ticket.OwnerUserName), NplnRoomViews.Matched(room, host, state.SessionToken(room, host)));
    }

    /// <summary>Отмена: отменённый в PENDING билет уносит свою комнату. false, если билета нет.</summary>
    public bool Cancel(string? name, string caller)
    {
        var ticket = Find(name);
        if (ticket is null)
        {
            return false;
        }

        if (ticket.OwnerUserName != caller)
        {
            throw new NplnSessionRefusal(NplnRefusal.PermissionDenied, "not the caller's ticket", "GameSessionCreationTicket", ticket.Id);
        }

        if (ticket.State == GameSessionCreationTicket.Types.State.Succeeded)
        {
            throw new NplnSessionRefusal(
                NplnRefusal.FailedPrecondition, "game session creation ticket already succeeded", "GameSessionCreationTicket", ticket.Id);
        }

        ticket.MoveTo(GameSessionCreationTicket.Types.State.Cancelled, state.Now);
        state.RemoveRoom(ticket.RoomId);
        return true;
    }

    /// <summary>Комната ушла: её ждущий билет отменяется, и поток отслеживания отвечает CANCELLED.</summary>
    public void RoomRemoved(string roomId)
    {
        foreach (var ticket in _tickets.Values.Where(ticket => ticket.RoomId == roomId && ticket.State == GameSessionCreationTicket.Types.State.Pending))
        {
            ticket.MoveTo(GameSessionCreationTicket.Types.State.Cancelled, state.Now);
        }
    }

    public void Expire(DateTimeOffset now)
    {
        foreach (var ticket in _tickets.Values.Where(ticket => ticket.State != GameSessionCreationTicket.Types.State.Pending && now - ticket.ChangedAt > state.Policy.TombstoneLifetime).ToArray())
        {
            _tickets.Remove(ticket.Id);
        }
    }

    private NplnCreationTicket? Find(string? name)
    {
        var id = NplnSessionNames.IdIn(name, NplnSessionNames.CreationTickets)
            ?? throw new NplnSessionRefusal(NplnRefusal.InvalidArgument, "game session creation ticket name is malformed", "GameSessionCreationTicket", name ?? string.Empty);
        return _tickets.GetValueOrDefault(id);
    }
}
