using System.Text.Json;
using RunX.ConsoleServices.Domain;
using RunX.Identity.Ports;
using RunX.UnitTests.Support.ConsoleServices;

namespace RunX.UnitTests;

/// <summary>
/// Проверки кода привязки консоли: код записан подписанным токеном из трёх частей
/// с алгоритмом HS256 и типом <c>link_code</c>; проверяются подпись, срок, тип и
/// состояние аккаунта; обмен кода выдаёт токен сессии и токены аккаунта нужному аккаунту.
/// </summary>
public sealed class ConsoleServicesLinkCodeTests
{
    private const string ClientId = "6ffd70c434d303c8";

    [Fact]
    public async Task Issue_WritesSignedThreePartTokenWithLinkCodeType()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync();

        var issued = context.LinkCodes.Issue(new AccountDirectoryEntry(account.Id, account.Nickname.Display));

        Assert.Equal(context.Clock.UtcNow + AccountLinkCodeService.Lifetime, issued.ExpiresAt);
        var parts = issued.Code.Split('.');
        Assert.Equal(3, parts.Length);

        var header = ConsoleAccountsTestContext.Header(issued.Code);
        // Заголовок из одного поля, как у кодов сервера аккаунтов.
        Assert.Equal("HS256", header.GetProperty("alg").GetString());
        Assert.Single(header.EnumerateObject());
        Assert.Equal("eyJhbGciOiJIUzI1NiJ9", parts[0]);

        var payload = ConsoleAccountsTestContext.Payload(issued.Code);
        Assert.Equal(AccountLinkCodeService.TokenType, payload.GetProperty("typ").GetString());
        Assert.Equal(AccountLinkCodeService.Issuer, payload.GetProperty("iss").GetString());
        Assert.Equal(AccountLinkCodeService.PlaceholderAudience, payload.GetProperty("aud").GetString());
        Assert.Equal(ConsoleAccountIds.NintendoAccountId(account.Id, context.Digest), payload.GetProperty("sub").GetString());
        Assert.Equal(account.Id.Value.ToString("x16"), payload.GetProperty(AccountTokenSubject.AccountIdClaim).GetString());
        Assert.Equal(issued.ExpiresAt.ToUnixTimeSeconds(), payload.GetProperty("exp").GetInt64());
        Assert.DoesNotContain(account.Nickname.Display, issued.Code, StringComparison.Ordinal);
        Assert.DoesNotContain(issued.Code, issued.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Issue_TwoCodesForOneAccountHaveDifferentIdentifiers()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync();
        var entry = new AccountDirectoryEntry(account.Id, account.Nickname.Display);

        var first = context.LinkCodes.Issue(entry);
        var second = context.LinkCodes.Issue(entry);

        Assert.NotEqual(first.Code, second.Code);
        Assert.NotEqual(
            ConsoleAccountsTestContext.Payload(first.Code).GetProperty("jti").GetString(),
            ConsoleAccountsTestContext.Payload(second.Code).GetProperty("jti").GetString());
    }

    [Fact]
    public async Task ReadActiveAsync_AcceptsIssuedCode()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync();

        var subject = await context.LinkCodes.ReadActiveAsync(context.LinkCodes.Issue(new AccountDirectoryEntry(account.Id, "Player")).Code, CancellationToken.None);

        Assert.NotNull(subject);
        Assert.Equal(account.Id, subject!.AccountId);
        Assert.Equal(ConsoleAccountIds.NintendoAccountId(account.Id, context.Digest), subject.NintendoAccountId);
        Assert.Equal(AccountLinkCodeService.PlaceholderAudience, subject.ClientId);
        Assert.Null(subject.Nonce);
    }

    [Fact]
    public async Task ReadActiveAsync_RejectsCodeAfterExpiry()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync();
        var code = context.LinkCodes.Issue(new AccountDirectoryEntry(account.Id, "Player")).Code;

        context.Clock.Advance(AccountLinkCodeService.Lifetime - TimeSpan.FromSeconds(1));
        Assert.NotNull(await context.LinkCodes.ReadActiveAsync(code, CancellationToken.None));

        context.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Null(await context.LinkCodes.ReadActiveAsync(code, CancellationToken.None));
    }

    [Fact]
    public async Task ReadActiveAsync_RejectsCodeOfUnavailableAccount()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync();
        var code = context.LinkCodes.Issue(new AccountDirectoryEntry(account.Id, "Player")).Code;

        context.Directory.MakeUnavailable(account.Id);

        Assert.Null(await context.LinkCodes.ReadActiveAsync(code, CancellationToken.None));
    }

    [Fact]
    public async Task ReadActiveAsync_RejectsForgedAndForeignCodes()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync();
        var code = context.LinkCodes.Issue(new AccountDirectoryEntry(account.Id, "Player")).Code;
        var separator = code.IndexOf('.', code.IndexOf('.') + 1);

        // Подделанная полезная нагрузка: код для другого аккаунта под подписью первого.
        var other = await context.RegisterAsync("Second");
        var otherCode = context.LinkCodes.Issue(new AccountDirectoryEntry(other.Id, "Second")).Code;
        var forged = code[..separator] + otherCode[otherCode.IndexOf('.', otherCode.IndexOf('.') + 1)..];
        // Код под чужим ключом.
        using var otherKey = ConsoleAccountsTestContext.Create();
        var foreignAccount = await otherKey.RegisterAsync();
        var foreign = otherKey.LinkCodes.Issue(new AccountDirectoryEntry(foreignAccount.Id, "Player")).Code;
        // Токен сессии сервера аккаунтов: тоже токен RunX, но другого типа и алгоритма.
        var sessionToken = context.TokenIssuer.IssueSessionToken(context.SubjectOf(account)).Token;

        Assert.Null(await context.LinkCodes.ReadActiveAsync(forged, CancellationToken.None));
        Assert.Null(await context.LinkCodes.ReadActiveAsync(foreign, CancellationToken.None));
        Assert.Null(await context.LinkCodes.ReadActiveAsync(sessionToken, CancellationToken.None));
        Assert.Null(await context.LinkCodes.ReadActiveAsync("runx-test-0001", CancellationToken.None));
        Assert.Null(await context.LinkCodes.ReadActiveAsync("a.b", CancellationToken.None));
        Assert.Null(await context.LinkCodes.ReadActiveAsync(string.Empty, CancellationToken.None));
    }

    [Fact]
    public async Task ExchangeSessionTokenAsync_IssuesSessionTokenThatExchangesForAccountTokens()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync();
        var code = context.LinkCodes.Issue(new AccountDirectoryEntry(account.Id, "Player")).Code;

        var sessionToken = await context.TokenService.ExchangeSessionTokenAsync(code, ClientId, CancellationToken.None);

        Assert.NotNull(sessionToken);
        var payload = ConsoleAccountsTestContext.Payload(sessionToken!);
        Assert.Equal(AccountTokenIssuer.SessionTokenType, payload.GetProperty("typ").GetString());
        Assert.Equal(ClientId, payload.GetProperty("aud").GetString());

        var result = await context.TokenService.ExchangeAsync(
            AccountTokenGrant.SessionToken, sessionToken!, null, null, CancellationToken.None);
        Assert.Equal(AccountTokenStatus.Ok, result.Status);
        Assert.Equal(account.Id, result.Tokens!.Subject.AccountId);
        Assert.Equal(ClientId, result.Tokens.Subject.ClientId);
        Assert.Equal(sessionToken, result.Tokens.SessionToken);
        Assert.Equal(AccountAuthorizationRequest.DefaultScope, result.Tokens.Scope);
    }

    [Fact]
    public async Task ExchangeSessionTokenAsync_KeepsPlaceholderAudienceForUnsuitableClientId()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync();
        var code = context.LinkCodes.Issue(new AccountDirectoryEntry(account.Id, "Player")).Code;

        foreach (var clientId in new string?[] { null, string.Empty, "with space", "line\nbreak", new string('x', AccountLinkCodeService.MaxClientIdLength + 1) })
        {
            var sessionToken = await context.TokenService.ExchangeSessionTokenAsync(code, clientId, CancellationToken.None);
            Assert.NotNull(sessionToken);
            Assert.Equal(AccountLinkCodeService.PlaceholderAudience, ConsoleAccountsTestContext.Payload(sessionToken!).GetProperty("aud").GetString());
        }

        var suited = await context.TokenService.ExchangeSessionTokenAsync(code, "client-1.2:3+4_5", CancellationToken.None);
        Assert.Equal("client-1.2:3+4_5", ConsoleAccountsTestContext.Payload(suited!).GetProperty("aud").GetString());
    }

    [Fact]
    public async Task ExchangeSessionTokenAsync_RejectsUnknownAndExpiredCodes()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync();
        var code = context.LinkCodes.Issue(new AccountDirectoryEntry(account.Id, "Player")).Code;

        Assert.Null(await context.TokenService.ExchangeSessionTokenAsync("runx-test-0001", ClientId, CancellationToken.None));

        context.Clock.Advance(AccountLinkCodeService.Lifetime);
        Assert.Null(await context.TokenService.ExchangeSessionTokenAsync(code, ClientId, CancellationToken.None));
    }

    [Fact]
    public async Task ExchangeAsync_AuthorizationCodeGrant_AcceptsLinkCodeDirectly()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync();
        var code = context.LinkCodes.Issue(new AccountDirectoryEntry(account.Id, "Player")).Code;

        var result = await context.TokenService.ExchangeAsync(AccountTokenGrant.AuthorizationCode, code, ConsoleTestRedirect, null, CancellationToken.None);
        var again = await context.TokenService.ExchangeAsync(AccountTokenGrant.AuthorizationCode, code, ConsoleTestRedirect, null, CancellationToken.None);

        Assert.Equal(AccountTokenStatus.Ok, result.Status);
        Assert.Equal(account.Id, result.Tokens!.Subject.AccountId);
        // Код привязки не расходуется: при сбое сети консоль повторяет обмен тем же кодом.
        Assert.Equal(AccountTokenStatus.Ok, again.Status);
        Assert.Equal(result.Tokens.Subject.AccountId, again.Tokens!.Subject.AccountId);
    }

    [Fact]
    public async Task ExchangeAsync_AuthorizationCodeGrant_RejectsLinkCodeOfUnavailableAccount()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync();
        var code = context.LinkCodes.Issue(new AccountDirectoryEntry(account.Id, "Player")).Code;
        context.Directory.MakeUnavailable(account.Id);

        Assert.Equal(AccountTokenStatus.InvalidGrant, (await context.TokenService.ExchangeAsync(AccountTokenGrant.AuthorizationCode, code, null, null, CancellationToken.None)).Status);
    }

    private const string ConsoleTestRedirect = "nintendo://account.nx.sys";
}
