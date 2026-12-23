using Nn.Npln.Matchmaking.V1;

namespace RunX.Npln.Domain.Sessions;

/// <summary>
/// Правила действия от имени других игроков. От имени второго игрока можно действовать только
/// по токену делегирования, который выдал этот сервер, и только если тот игрок выдал его вызывающему.
/// </summary>
public static class NplnPartyRules
{
    public const int MaxSize = 4;

    /// <summary>Игроки, которые действием need доверили вызывающему mandatary действовать за себя.</summary>
    public static HashSet<string> DelegatedTo(
        NplnSessionTokenIssuer tokens,
        IEnumerable<string> jwt,
        string mandatary,
        DelegationAction need,
        DateTimeOffset now,
        string tenantId)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var token in jwt)
        {
            var credential = tokens.ReadDelegation(token, now);
            if (credential is not null
                && credential.Mandatary == mandatary
                && credential.TenantId == tenantId
                && Allows(credential.Grants, need))
            {
                names.Add(credential.Delegator);
            }
        }

        return names;
    }

    /// <summary>Без действия или без списка действий токен разрешает всё; иначе нужно нужное действие или ANY_PARTICIPATION.</summary>
    public static bool Allows(IReadOnlyList<DelegationAction> actions, DelegationAction need) =>
        need == DelegationAction.Unspecified
        || actions.Count == 0
        || actions.Any(action => action == need || action == DelegationAction.AnyParticipation);

    /// <summary>Билет подбора: от одного до четырёх игроков, среди них вызывающий.</summary>
    public static NplnParty ForTicket(
        NplnSessionTokenIssuer tokens,
        NplnCall call,
        IReadOnlyList<UserDefinition> definitions,
        IEnumerable<string> jwt,
        DateTimeOffset now)
    {
        if (definitions.Count == 0 || definitions.Count > MaxSize)
        {
            throw new NplnSessionRefusal(NplnRefusal.InvalidArgument, "a ticket carries one to four user definitions");
        }

        var party = Resolve(tokens, call, definitions, jwt, now);
        if (party.Seats.Count > 1 && party.Seats.All(seat => seat.UserName != party.Caller))
        {
            throw new NplnSessionRefusal(NplnRefusal.PermissionDenied, "a ticket must include its caller");
        }

        return party;
    }

    /// <summary>Вход в комнату: без определений входит вызывающий.</summary>
    public static NplnParty ForJoin(
        NplnSessionTokenIssuer tokens,
        NplnCall call,
        IReadOnlyList<UserDefinition> definitions,
        IEnumerable<string> jwt,
        DateTimeOffset now) => Resolve(tokens, call, definitions, jwt, now);

    /// <summary>Список include_id_token_users называет игрока по ресурсу или по идентификатору; current означает вызывающего.</summary>
    public static bool WantsToken(IReadOnlyList<string> include, string userName, string caller) => include.Any(user =>
    {
        var id = NplnNames.LastSegment(user);
        return id == userName || (id == "current" && userName == caller);
    });

    private static NplnParty Resolve(
        NplnSessionTokenIssuer tokens,
        NplnCall call,
        IReadOnlyList<UserDefinition> definitions,
        IEnumerable<string> jwt,
        DateTimeOffset now)
    {
        var caller = call.UserName!;
        var seats = new List<(string UserName, UserDefinition Definition)>();
        if (definitions.Count == 0)
        {
            seats.Add((caller, NplnRoomViews.Definition(call.TenantResourceName, caller, null)));
        }

        foreach (var definition in definitions)
        {
            var userName = NplnSessionNames.UserOf(definition.User);
            if (userName.Length == 0)
            {
                userName = caller;
            }

            if (seats.Any(seat => seat.UserName == userName))
            {
                throw new NplnSessionRefusal(NplnRefusal.InvalidArgument, "a request names one player twice");
            }

            seats.Add((userName, NplnRoomViews.Definition(call.TenantResourceName, userName, definition)));
        }

        var delegated = DelegatedTo(
            tokens, jwt, caller, DelegationAction.AnyParticipation, now, NplnNames.LastSegment(call.TenantResourceName));
        if (seats.Any(seat => seat.UserName != caller && !delegated.Contains(seat.UserName)))
        {
            throw new NplnSessionRefusal(
                NplnRefusal.PermissionDenied,
                "acting for another player requires a user delegation token issued to the caller");
        }

        return new NplnParty(caller, seats);
    }
}
