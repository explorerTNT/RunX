using Nn.Npln.Auth.V1;
using RunX.ConsoleServices.Domain;
using RunX.Identity.Domain;
using RunX.Npln.Domain;

namespace RunX.NplnTests.Content;

/// <summary>Второй игрок тестового сервера: для проверок чужих документов и голосов.</summary>
internal static class ContentTestPlayer
{
    private const string ExternalId = "fedcba9876543210";

    public static async Task<(string AccessToken, string UserName)> SignInAsync(NplnTestServer server)
    {
        await server.Accounts.TryAddUserAsync(
            BaasUser.CreateLinked(ExternalId, new AccountId(0x1111111111111111UL), "runx:na:0000000000000002", "SW-0000-0000-0001", DateTimeOffset.UnixEpoch),
            CancellationToken.None);
        using var channel = server.CreateChannel();
        var response = await new Auth.AuthClient(channel).IssuePrearrangedUserTokenAsync(new IssuePrearrangedUserTokenRequest
        {
            Tenant = NplnNames.CurrentTenant,
            ExternalIdToken = new ExternalIdToken { NsaIdToken = server.IssueConsoleIdToken(ExternalId) },
        }, NplnTestServer.TenantMetadata());
        return (response.Token.AccessToken, NplnNames.LastSegment(response.Token.User));
    }
}
