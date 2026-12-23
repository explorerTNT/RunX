using Grpc.Net.Client;
using RunX.ConsoleServices.Domain;
using RunX.Identity.Domain;
using RunX.Npln.Domain;

namespace RunX.NplnTests.Social;

/// <summary>Тестовый сервер NPLN с социальными службами и игроки тенанта: первый, второй, третий.</summary>
public sealed record SocialTestContext(NplnTestServer Server, SocialTestDirectory Directory)
{
    public const string SecondProfile = "fedcba9876543210";
    public const string ThirdProfile = "aaaaaaaaaaaaaaaa";

    private static ulong _account = 0x5A5A5A5A5A5A5A5AUL;

    /// <summary>Игра: канал HTTP/2 к тестовому серверу.</summary>
    public GrpcChannel CreateChannel() => Server.CreateChannel();

    /// <summary>Вход игроком. Профиль консоли добавляется в хранилище сервера, если его там нет.</summary>
    public async Task<SocialTestPlayer> SignInAsync(string externalId)
    {
        await Server.Accounts.TryAddUserAsync(
            BaasUser.CreateLinked(externalId, new AccountId(++_account), "runx:na:" + externalId, "SW-0000-0000-0001", DateTimeOffset.UnixEpoch),
            CancellationToken.None);
        using var channel = Server.CreateChannel();
        var response = await new Nn.Npln.Auth.V1.Auth.AuthClient(channel).IssuePrearrangedUserTokenAsync(
            new Nn.Npln.Auth.V1.IssuePrearrangedUserTokenRequest
            {
                Tenant = NplnNames.CurrentTenant,
                ExternalIdToken = new Nn.Npln.Auth.V1.ExternalIdToken { NsaIdToken = Server.IssueConsoleIdToken(externalId) },
            },
            NplnTestServer.TenantMetadata());
        return new SocialTestPlayer(response.Token.AccessToken, NplnNames.LastSegment(response.Token.User));
    }

    /// <summary>Вход первым игроком: профиль тестового сервера.</summary>
    public Task<SocialTestPlayer> SignInFirstAsync() => SignInAsync(Server.ExternalId);

    /// <summary>Вход вторым игроком.</summary>
    public Task<SocialTestPlayer> SignInSecondAsync() => SignInAsync(SecondProfile);

    /// <summary>Вход третьим игроком.</summary>
    public Task<SocialTestPlayer> SignInThirdAsync() => SignInAsync(ThirdProfile);
}
