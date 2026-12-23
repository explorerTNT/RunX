using System.Buffers.Text;
using System.Text.Json;
using Grpc.Core;
using Nn.Npln.Auth.V1;
using RunX.Npln.Domain;

namespace RunX.NplnTests;

/// <summary>Служба входа и справочник игроков глазами настоящей консоли.</summary>
public sealed class AuthServiceTests
{
    [Fact]
    public async Task IssuePrearrangedUserToken_ForLinkedProfile_IssuesTokenWithRights()
    {
        await using var server = await NplnTestServer.StartAsync();
        using var channel = server.CreateChannel();
        var request = new IssuePrearrangedUserTokenRequest
        {
            Tenant = NplnNames.CurrentTenant,
            UserIndex = 0,
            ExternalIdToken = new ExternalIdToken { NsaIdToken = server.IssueConsoleIdToken() },
        };

        using var call = new Auth.AuthClient(channel).IssuePrearrangedUserTokenAsync(request, NplnTestServer.TenantMetadata());
        Assert.Equal("Unary", (await call.ResponseHeadersAsync).GetValue("npln-grpc-type"));
        var response = await call;
        Assert.Equal(NplnTestServer.TenantResource + "/users/" + server.UserName, response.User.Name);
        Assert.Equal(0, response.User.ShortId);
        Assert.Equal(response.User.Name, response.Token.User);
        var parts = response.Token.AccessToken.Split('.');
        Assert.Equal(3, parts.Length);
        using var claims = JsonDocument.Parse(Base64Url.DecodeFromChars(parts[1]).AsMemory());
        var root = claims.RootElement;
        Assert.Equal(server.UserName, root.GetProperty("sub").GetString());
        var npln = root.GetProperty("npln");
        Assert.Equal(NplnTestServer.TenantId, npln.GetProperty("tid").GetString());
        Assert.Equal(NplnTestServer.SplatoonTitleId, npln.GetProperty("app_id").GetString());
        Assert.Equal(server.ExternalId, npln.GetProperty("ext_id").GetString());
        Assert.Equal("**", npln.GetProperty("authorization").GetProperty("allow")[0].GetString());
        Assert.False(npln.GetProperty("authorization").GetProperty("nso_restricted").GetBoolean());
        Assert.Equal(TimeSpan.FromHours(8), response.Token.Ttl.ToTimeSpan());
    }

    [Fact]
    public async Task GetUser_WithAccessToken_ReturnsCallerResource()
    {
        await using var server = await NplnTestServer.StartAsync();
        var (accessToken, userName) = await server.SignInAsync();
        using var channel = server.CreateChannel();

        var user = await new UserService.UserServiceClient(channel).GetUserAsync(
            new GetUserRequest { Name = NplnNames.CurrentTenant + "/users/current" },
            NplnTestServer.CallerMetadata(accessToken, userName));

        Assert.Equal(NplnTestServer.TenantResource + "/users/" + userName, user.Name);
        Assert.True(user.ShortId > 0);
    }

    [Fact]
    public async Task Call_WithoutTenantMetadata_IsUnimplementedWithDetail()
    {
        await using var server = await NplnTestServer.StartAsync();
        using var channel = server.CreateChannel();

        var exception = await Assert.ThrowsAsync<RpcException>(async () =>
            await new UserService.UserServiceClient(channel).GetUserAsync(new GetUserRequest(), new Metadata()));

        Assert.Equal(StatusCode.Unimplemented, exception.StatusCode);
        Assert.Equal(Nn.Npln.Errdetails.NError.DetailCodeTypeOneofCase.UnimplementedDetailCode, NplnTestServer.ErrorDetail(exception)?.DetailCodeTypeCase);
    }

    [Fact]
    public async Task GetUser_WithoutToken_IsUnauthenticatedWithTokenInvalid()
    {
        await using var server = await NplnTestServer.StartAsync();
        using var channel = server.CreateChannel();

        var exception = await Assert.ThrowsAsync<RpcException>(async () =>
            await new UserService.UserServiceClient(channel).GetUserAsync(new GetUserRequest(), NplnTestServer.TenantMetadata()));

        Assert.Equal(StatusCode.Unauthenticated, exception.StatusCode);
        Assert.Equal(Nn.Npln.Errdetails.NError.Types.UnauthenticatedDetailCode.UnauthenticatedTokenInvalid, NplnTestServer.ErrorDetail(exception)?.UnauthenticatedDetailCode);
    }

    [Fact]
    public async Task IssuePrearrangedUserToken_ForExpiredIdToken_IsUnauthenticatedExpired()
    {
        await using var server = await NplnTestServer.StartAsync();
        using var channel = server.CreateChannel();

        var exception = await Assert.ThrowsAsync<RpcException>(async () =>
            await new Auth.AuthClient(channel).IssuePrearrangedUserTokenAsync(new IssuePrearrangedUserTokenRequest
            {
                Tenant = NplnTestServer.TenantResource,
                ExternalIdToken = new ExternalIdToken { NsaIdToken = server.IssueConsoleIdToken(expiresAt: TimeProvider.System.GetUtcNow().AddHours(-2)) },
            }, NplnTestServer.TenantMetadata()));

        Assert.Equal(StatusCode.Unauthenticated, exception.StatusCode);
        Assert.Equal(Nn.Npln.Errdetails.NError.Types.UnauthenticatedDetailCode.UnauthenticatedTokenExpired, NplnTestServer.ErrorDetail(exception)?.UnauthenticatedDetailCode);
    }

    [Fact]
    public async Task IssuePrearrangedUserToken_ForUnlinkedProfile_IsUnauthenticatedInvalidAccount()
    {
        await using var server = await NplnTestServer.StartAsync();
        using var channel = server.CreateChannel();

        var exception = await Assert.ThrowsAsync<RpcException>(async () =>
            await new Auth.AuthClient(channel).IssuePrearrangedUserTokenAsync(new IssuePrearrangedUserTokenRequest
            {
                Tenant = NplnTestServer.TenantResource,
                ExternalIdToken = new ExternalIdToken { NsaIdToken = server.IssueConsoleIdToken(externalId: "ffffffffffffffff") },
            }, NplnTestServer.TenantMetadata()));

        Assert.Equal(StatusCode.Unauthenticated, exception.StatusCode);
        Assert.Equal(Nn.Npln.Errdetails.NError.Types.UnauthenticatedDetailCode.UnauthenticatedInvalidAccount, NplnTestServer.ErrorDetail(exception)?.UnauthenticatedDetailCode);
    }

    [Fact]
    public async Task RefreshToken_OnceUsed_CannotBeReused()
    {
        await using var server = await NplnTestServer.StartAsync();
        var (accessToken, userName) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        var client = new Auth.AuthClient(channel);
        var first = await client.IssuePrearrangedUserTokenAsync(new IssuePrearrangedUserTokenRequest
        {
            Tenant = NplnTestServer.TenantResource,
            ExternalIdToken = new ExternalIdToken { NsaIdToken = server.IssueConsoleIdToken() },
        }, NplnTestServer.TenantMetadata());

        var refreshed = await client.RefreshTokenAsync(
            new RefreshTokenRequest { User = first.Token.User, RefreshToken = first.Token.RefreshToken },
            NplnTestServer.CallerMetadata(accessToken, userName));

        Assert.NotEqual(first.Token.RefreshToken, refreshed.Token.RefreshToken);
        Assert.NotEqual(first.Token.AccessToken, refreshed.Token.AccessToken);
    }
}
