using RunX.ConsoleServices.Domain;
using RunX.Identity.Domain;
using RunX.Identity.Ports;
using RunX.UnitTests.Support.ConsoleServices;

namespace RunX.UnitTests;

/// <summary>
/// Проверки кода привязки консоли: код это случайная строка base64url, на сервере хранится
/// только хеш её значения; проверяются запись, срок и состояние аккаунта; обмен способом
/// <c>authorization_code</c> (так консоль обменивает код из адреса возврата) выдаёт токены
/// с идентификатором клиента консоли в аудитории, повторный обмен тем же кодом проходит.
/// </summary>
public sealed class ConsoleServicesLinkCodeTests
{
    private const string ClientId = AccountLinkCodeService.ConsoleClientId;
    private const string ConsoleTestRedirect = "nintendo://account.nx.sys";

    [Fact]
    public async Task IssueAsync_WritesRandomCodeAndStoresOnlyItsHash()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync();

        var issued = await context.LinkCodes.IssueAsync(Entry(account), CancellationToken.None);

        Assert.Equal(context.Clock.UtcNow + AccountLinkCodeService.Lifetime, issued.ExpiresAt);
        Assert.Equal(43, issued.Code.Length);
        Assert.Matches("^[A-Za-z0-9_-]{43}$", issued.Code);
        Assert.Equal(1, context.LinkCodeStore.Count);
        Assert.DoesNotContain(account.Nickname.Display, issued.Code, StringComparison.Ordinal);

        // Изменённое значение неизвестно хранилищу: значения кода сервер не хранит.
        var altered = (issued.Code[0] == 'A' ? "B" : "A") + issued.Code[1..];
        Assert.Null(await context.LinkCodes.ReadActiveAsync(altered, CancellationToken.None));
    }

    [Fact]
    public async Task IssueAsync_TwoCodesForOneAccountDiffer()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync();

        var first = await context.LinkCodes.IssueAsync(Entry(account), CancellationToken.None);
        var second = await context.LinkCodes.IssueAsync(Entry(account), CancellationToken.None);

        Assert.NotEqual(first.Code, second.Code);
        Assert.Equal(2, context.LinkCodeStore.Count);
    }

    [Fact]
    public async Task ReadActiveAsync_AcceptsIssuedCode()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync();

        var subject = await context.LinkCodes.ReadActiveAsync(await context.IssueLinkCodeAsync(account), CancellationToken.None);

        Assert.NotNull(subject);
        Assert.Equal(account.Id, subject!.AccountId);
        Assert.Equal(ConsoleAccountIds.NintendoAccountId(account.Id, context.Digest), subject.NintendoAccountId);
        Assert.Equal(ClientId, subject.ClientId);
        Assert.Null(subject.Nonce);
    }

    [Fact]
    public async Task ReadActiveAsync_RejectsCodeAfterExpiry()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync();
        var code = await context.IssueLinkCodeAsync(account);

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
        var code = await context.IssueLinkCodeAsync(account);
        context.Directory.MakeUnavailable(account.Id);

        Assert.Null(await context.LinkCodes.ReadActiveAsync(code, CancellationToken.None));
    }

    [Fact]
    public async Task ReadActiveAsync_RejectsUnknownAndForeignCodes()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync();

        // Код другого запуска сервера: хранилище в памяти, записи о нём нет.
        using var other = ConsoleAccountsTestContext.Create();
        var foreign = await other.IssueLinkCodeAsync(await other.RegisterAsync());

        // Токен сессии сервера аккаунтов: тоже учётные данные RunX, но кодом не является.
        var sessionToken = context.TokenIssuer.IssueSessionToken(context.SubjectOf(account)).Token;

        Assert.Null(await context.LinkCodes.ReadActiveAsync(foreign, CancellationToken.None));
        Assert.Null(await context.LinkCodes.ReadActiveAsync(sessionToken, CancellationToken.None));
        Assert.Null(await context.LinkCodes.ReadActiveAsync("runx-test-0001", CancellationToken.None));
        Assert.Null(await context.LinkCodes.ReadActiveAsync(string.Empty, CancellationToken.None));
    }

    [Fact]
    public async Task ExchangeAsync_AuthorizationCodeGrant_IssuesTokensForConsoleClient()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync();
        var code = await context.IssueLinkCodeAsync(account);

        // Так обменивает консоль: адрес возврата и верификатор PKCE к коду привязки не привязаны.
        var result = await context.TokenService.ExchangeAsync(
            AccountTokenGrant.AuthorizationCode, code, ConsoleTestRedirect, null, CancellationToken.None);

        Assert.Equal(AccountTokenStatus.Ok, result.Status);
        Assert.Equal(account.Id, result.Tokens!.Subject.AccountId);
        Assert.Equal(ClientId, result.Tokens.Subject.ClientId);
        foreach (var token in new[] { result.Tokens.AccessToken.Token, result.Tokens.IdToken.Token, result.Tokens.SessionToken })
        {
            Assert.Equal(ClientId, ConsoleAccountsTestContext.Payload(token).GetProperty("aud").GetString());
        }
    }

    [Fact]
    public async Task ExchangeAsync_AuthorizationCodeGrant_DoesNotConsumeLinkCode()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync();
        var code = await context.IssueLinkCodeAsync(account);

        var first = await context.TokenService.ExchangeAsync(AccountTokenGrant.AuthorizationCode, code, ConsoleTestRedirect, null, CancellationToken.None);
        // При сбое сети консоль повторяет обмен тем же кодом.
        var again = await context.TokenService.ExchangeAsync(AccountTokenGrant.AuthorizationCode, code, null, null, CancellationToken.None);

        Assert.Equal(AccountTokenStatus.Ok, first.Status);
        Assert.Equal(AccountTokenStatus.Ok, again.Status);
        Assert.Equal(first.Tokens!.Subject.AccountId, again.Tokens!.Subject.AccountId);
    }

    [Fact]
    public async Task ExchangeAsync_AuthorizationCodeGrant_RejectsUnknownAndUnavailable()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync();
        var code = await context.IssueLinkCodeAsync(account);

        Assert.Equal(AccountTokenStatus.InvalidGrant,
            (await context.TokenService.ExchangeAsync(AccountTokenGrant.AuthorizationCode, "runx-test-0001", ConsoleTestRedirect, null, CancellationToken.None)).Status);

        context.Directory.MakeUnavailable(account.Id);
        Assert.Equal(AccountTokenStatus.InvalidGrant,
            (await context.TokenService.ExchangeAsync(AccountTokenGrant.AuthorizationCode, code, ConsoleTestRedirect, null, CancellationToken.None)).Status);
    }

    [Fact]
    public async Task ExchangeSessionTokenAsync_IssuesSessionTokenThatExchangesForAccountTokens()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync();
        var code = await context.IssueLinkCodeAsync(account);

        var sessionToken = await context.TokenService.ExchangeSessionTokenAsync(code, ClientId, CancellationToken.None);

        Assert.NotNull(sessionToken);
        var payload = ConsoleAccountsTestContext.Payload(sessionToken!);
        Assert.Equal(AccountTokenIssuer.SessionTokenType, payload.GetProperty("typ").GetString());
        Assert.Equal(ClientId, payload.GetProperty("aud").GetString());

        var result = await context.TokenService.ExchangeAsync(
            AccountTokenGrant.SessionToken, sessionToken!, null, null, CancellationToken.None);
        Assert.Equal(AccountTokenStatus.Ok, result.Status);
        Assert.Equal(account.Id, result.Tokens!.Subject.AccountId);
        Assert.Equal(sessionToken, result.Tokens.SessionToken);
    }

    [Fact]
    public async Task ExchangeSessionTokenAsync_KeepsConsoleClientIdForUnsuitableClientId()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync();
        var code = await context.IssueLinkCodeAsync(account);

        foreach (var clientId in new string?[] { null, string.Empty, "with space", "line\nbreak", new string('x', AccountLinkCodeService.MaxClientIdLength + 1) })
        {
            var sessionToken = await context.TokenService.ExchangeSessionTokenAsync(code, clientId, CancellationToken.None);
            Assert.NotNull(sessionToken);
            Assert.Equal(ClientId, ConsoleAccountsTestContext.Payload(sessionToken!).GetProperty("aud").GetString());
        }

        var suited = await context.TokenService.ExchangeSessionTokenAsync(code, "client-1.2:3+4_5", CancellationToken.None);
        Assert.Equal("client-1.2:3+4_5", ConsoleAccountsTestContext.Payload(suited!).GetProperty("aud").GetString());
    }

    [Fact]
    public async Task ExchangeSessionTokenAsync_RejectsUnknownAndExpiredCodes()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync();
        var code = await context.IssueLinkCodeAsync(account);

        Assert.Null(await context.TokenService.ExchangeSessionTokenAsync("runx-test-0001", ClientId, CancellationToken.None));

        context.Clock.Advance(AccountLinkCodeService.Lifetime);
        Assert.Null(await context.TokenService.ExchangeSessionTokenAsync(code, ClientId, CancellationToken.None));
    }

    private static AccountDirectoryEntry Entry(Account account) => new(account.Id, account.Nickname.Display);
}
