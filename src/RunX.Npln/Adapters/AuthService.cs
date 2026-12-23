using Google.Protobuf;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Nn.Npln.Auth.V1;
using RunX.Npln.Domain;
using RunX.Npln.Ports;

namespace RunX.Npln.Adapters;

/// <summary>
/// Служба входа nn.npln.auth.v1.Auth. Первый вызов игры: по токену профиля консоли выдаётся токен доступа,
/// с которым идут все остальные вызовы.
/// </summary>
public sealed class AuthService(
    NplnTenant tenant,
    NplnOptions options,
    NplnIdentityResolver identities,
    INplnPlayerDirectory directory,
    INplnUserRegistry registry,
    NplnTokenIssuer tokens,
    INplnRefreshTokenStore refreshTokens,
    TimeProvider clock) : Auth.AuthBase
{
    public override async Task<IssuePrearrangedUserTokenResponse> IssuePrearrangedUserToken(IssuePrearrangedUserTokenRequest request, ServerCallContext context)
    {
        var tenantResource = NplnNames.ResolveTenant(request.Tenant, tenant);
        var player = await RequirePlayerAsync(request.ExternalIdToken?.NsaIdToken, context, context.CancellationToken).ConfigureAwait(false);
        return new IssuePrearrangedUserTokenResponse
        {
            User = new User { Name = UserPath(tenantResource, player), ShortId = request.UserIndex },
            Token = NewToken(player, tenantResource),
        };
    }

    public override async Task<User> CreateUser(CreateUserRequest request, ServerCallContext context)
    {
        var tenantResource = NplnNames.ResolveTenant(request.Parent, tenant);
        var player = await RequirePlayerAsync(request.ExternalIdToken?.NsaIdToken, context, context.CancellationToken).ConfigureAwait(false);
        return new User { Name = UserPath(tenantResource, player), ShortId = registry.ShortId(player.UserName) };
    }

    public override async Task<IssueTokenResponse> IssueToken(IssueTokenRequest request, ServerCallContext context)
    {
        var tenantResource = NplnNames.ResolveTenant(request.User, tenant);
        var player = await RequirePlayerAsync(request.ExternalIdToken?.NsaIdToken, context, context.CancellationToken).ConfigureAwait(false);
        return new IssueTokenResponse { Token = NewToken(player, tenantResource) };
    }

    public override async Task<IssueAnonymousUserTokenResponse> IssueAnonymousUserToken(IssueAnonymousUserTokenRequest request, ServerCallContext context)
    {
        var tenantResource = NplnNames.ResolveTenant(request.Tenant, tenant);
        var player = await RequirePlayerAsync(request.ExternalIdToken?.NsaIdToken, context, context.CancellationToken).ConfigureAwait(false);
        return new IssueAnonymousUserTokenResponse { Token = NewToken(player, tenantResource) };
    }

    public override async Task<RefreshTokenResponse> RefreshToken(RefreshTokenRequest request, ServerCallContext context)
    {
        var call = NplnCalls.RequireUser(context);
        var player = await PlayerFromRefreshAsync(request.RefreshToken, call, context.CancellationToken).ConfigureAwait(false);
        return new RefreshTokenResponse { Token = NewToken(player, call.TenantResourceName) };
    }

    public override async Task<RefreshAnonymousTokenResponse> RefreshAnonymousUserToken(RefreshAnonymousTokenRequest request, ServerCallContext context)
    {
        var call = NplnCalls.RequireUser(context);
        var player = await PlayerFromRefreshAsync(request.RefreshToken, call, context.CancellationToken).ConfigureAwait(false);
        return new RefreshAnonymousTokenResponse { Token = NewToken(player, call.TenantResourceName) };
    }

    public override Task<Empty> ValidateToken(Empty request, ServerCallContext context)
    {
        _ = NplnCalls.From(context);
        return Task.FromResult(new Empty());
    }

    public override Task<ListUsersResponse> ListUsers(ListUsersRequest request, ServerCallContext context)
    {
        _ = NplnCalls.RequireUser(context);
        return Task.FromResult(new ListUsersResponse());
    }

    public override Task<Empty> DeleteUser(DeleteUserRequest request, ServerCallContext context)
    {
        _ = NplnCalls.RequireUser(context);
        return Task.FromResult(new Empty());
    }

    private async Task<NplnPlayer> RequirePlayerAsync(string? idToken, ServerCallContext context, CancellationToken cancellationToken)
    {
        var player = await identities.RequireAsync(idToken, tenant, cancellationToken).ConfigureAwait(false);
        registry.Remember(player);
        return player;
    }

    private async Task<NplnPlayer> PlayerFromRefreshAsync(string refreshToken, NplnCall call, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrEmpty(refreshToken))
        {
            var session = await refreshTokens.TakeAsync(refreshToken, cancellationToken).ConfigureAwait(false);
            if (session is not null)
            {
                var known = registry.FindByUserName(session.UserName);
                if (known is not null)
                {
                    return known;
                }
            }
        }

        return await directory.FindByExternalIdAsync(call.ExternalId!, cancellationToken).ConfigureAwait(false)
            ?? throw NplnErrors.Unauthenticated("identity could not be resolved");
    }

    private Token NewToken(NplnPlayer player, string tenantResource)
    {
        var refreshToken = Guid.NewGuid().ToString();
        _ = refreshTokens.SaveAsync(refreshToken, new NplnRefreshSession(player.UserName, player.ExternalId, tenantResource), CancellationToken.None);
        var claims = NplnAccessToken.Issue(clock.GetUtcNow(), options.TokenLifetime, player, tenant);
        return new Token
        {
            User = UserPath(tenantResource, player),
            AccessToken = tokens.Sign(claims),
            RefreshToken = refreshToken,
            Ttl = Duration.FromTimeSpan(options.TokenLifetime),
        };
    }

    private static string UserPath(string tenantResource, NplnPlayer player) => tenantResource + "/users/" + player.UserName;
}
