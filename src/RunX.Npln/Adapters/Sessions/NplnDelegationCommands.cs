using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using Nn.Npln.Matchmaking.V1;
using RunX.Npln.Domain;
using RunX.Npln.Domain.Sessions;

namespace RunX.Npln.Adapters.Sessions;

/// <summary>Токен делегирования и токены сессий участников: действовать за другого игрока можно только по его токену делегирования.</summary>
public sealed class NplnDelegationCommands(
    NplnSessionRunner runner,
    NplnSessionTokenIssuer tokens,
    NplnSessionPolicy policy,
    TimeProvider clock,
    ILogger<NplnDelegationCommands> logger)
{
    public IssueUserDelegationTokenResponse IssueDelegation(IssueUserDelegationTokenRequest request, ServerCallContext context)
    {
        var call = NplnCalls.RequireUser(context);
        var caller = call.UserName!;
        var delegator = NplnNames.LastSegment(request.DelegatorUser);
        if (delegator.Length == 0 || delegator == "current")
        {
            delegator = caller;
        }

        if (delegator != caller)
        {
            throw NplnErrors.PermissionDenied("a player may only issue a delegation token for themselves");
        }

        var mandatary = NplnNames.LastSegment(request.MandataryUser);
        if (mandatary == "current")
        {
            mandatary = caller;
        }

        if (mandatary.Length == 0)
        {
            throw NplnRefusals.ToRpc(new NplnSessionRefusal(NplnRefusal.InvalidArgument, "mandatary_user is required"));
        }

        var tenant = call.TenantResourceName;
        var token = tokens.Issue(NplnDelegationCredential.Issue(
            clock.GetUtcNow(), policy.DelegationLifetime, delegator, mandatary, NplnNames.LastSegment(tenant), request.DelegationActions));
        logger.LogInformation("IssueUserDelegationToken: действий {Actions}", request.DelegationActions.Count);
        return new IssueUserDelegationTokenResponse
        {
            UserDelegationDetail = new UserDelegationDetail
            {
                DelegatorUser = NplnSessionNames.User(tenant, delegator),
                MandataryUser = NplnSessionNames.User(tenant, mandatary),
                Attributes = request.Attributes,
                DelegationActions = { request.DelegationActions },
                UserDelegationToken = token,
                Ttl = Duration.FromTimeSpan(policy.DelegationLifetime),
            },
        };
    }

    public Task<IssueMatchmakingIdTokenResponse> IssueSessionTokensAsync(IssueMatchmakingIdTokenRequest request, ServerCallContext context)
    {
        var call = NplnCalls.RequireUser(context);
        return runner.RunAsync(state => state.Rooms.IssueIdTokens(request, call));
    }
}
