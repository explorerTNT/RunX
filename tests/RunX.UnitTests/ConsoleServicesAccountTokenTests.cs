using System.Buffers.Text;
using System.Text;
using RunX.ConsoleServices.Domain;
using RunX.Identity.Domain;
using RunX.UnitTests.Support.ConsoleServices;

namespace RunX.UnitTests;

/// <summary>
/// Обмен на токены сервера аккаунтов: код авторизации расходуется за один обмен
/// и живёт десять минут, токен обновления и токен сессии обмениваются многократно,
/// пока не истекли, а токен, выданный настоящим сервером или для чужого redirect_uri,
/// получает отказ invalid_grant. Сроки проверяются на переставляемых часах.
/// </summary>
public sealed class ConsoleServicesAccountTokenTests
{
    private const string RedirectUri = "nintendo://account.nx.sys";

    [Fact]
    public async Task AuthorizationCode_CanBeExchangedOnlyOnce()
    {
        using var context = ConsoleAccountsTestContext.Create();
        await context.RegisterAsync();
        var code = await context.SignInForCodeAsync();

        var first = await context.TokenService.ExchangeAsync(AccountTokenGrant.AuthorizationCode, code, RedirectUri, null, CancellationToken.None);
        var second = await context.TokenService.ExchangeAsync(AccountTokenGrant.AuthorizationCode, code, RedirectUri, null, CancellationToken.None);

        Assert.Equal(AccountTokenStatus.Ok, first.Status);
        Assert.Equal(AccountTokenStatus.InvalidGrant, second.Status);
        Assert.Null(second.Tokens);
        Assert.NotNull(first.Tokens);
    }

    [Fact]
    public async Task AuthorizationCode_ExpiresAfterTenMinutes()
    {
        using var context = ConsoleAccountsTestContext.Create();
        await context.RegisterAsync();
        var code = await context.SignInForCodeAsync();

        context.Clock.Advance(TimeSpan.FromMinutes(10));
        var result = await context.TokenService.ExchangeAsync(AccountTokenGrant.AuthorizationCode, code, RedirectUri, null, CancellationToken.None);

        Assert.Equal(AccountTokenStatus.InvalidGrant, result.Status);
        Assert.Equal(0, context.CodeStore.Count);
    }

    [Fact]
    public async Task AuthorizationCode_IsRejectedBeforeTenMinutes()
    {
        using var context = ConsoleAccountsTestContext.Create();
        await context.RegisterAsync();
        var code = await context.SignInForCodeAsync();

        context.Clock.Advance(TimeSpan.FromMinutes(9));
        var result = await context.TokenService.ExchangeAsync(AccountTokenGrant.AuthorizationCode, code, RedirectUri, null, CancellationToken.None);

        Assert.Equal(AccountTokenStatus.Ok, result.Status);
    }

    [Fact]
    public async Task AuthorizationCode_IsBoundToRedirectUri()
    {
        using var context = ConsoleAccountsTestContext.Create();
        await context.RegisterAsync();
        var code = await context.SignInForCodeAsync();

        var other = await context.TokenService.ExchangeAsync(AccountTokenGrant.AuthorizationCode, code, "nintendo://other.nx.sys", null, CancellationToken.None);

        Assert.Equal(AccountTokenStatus.InvalidGrant, other.Status);
        // Код израсходован неудачной попыткой: перебор адресов возврата по одному коду невозможен.
        Assert.Equal(AccountTokenStatus.InvalidGrant, (await context.TokenService.ExchangeAsync(AccountTokenGrant.AuthorizationCode, code, RedirectUri, null, CancellationToken.None)).Status);
    }

    [Fact]
    public async Task TokenSet_MatchesProtocol()
    {
        using var context = ConsoleAccountsTestContext.Create();
        await context.RegisterAsync();

        var set = (await context.TokenService.ExchangeAsync(AccountTokenGrant.AuthorizationCode, await context.SignInForCodeAsync(), RedirectUri, null, CancellationToken.None)).Tokens!;

        Assert.Equal(900, set.AccessToken.ExpiresIn);
        Assert.Equal("nx", set.Scope);
        var access = JsonWebToken.Parse(set.AccessToken.Token);
        Assert.Equal(AccountTokenIssuer.KeysUrl, access.Header.GetProperty("jku").GetString());
        Assert.Equal(context.Keys.AccountsKid, access.Header.GetProperty("kid").GetString());
        var accessPayload = access.Payload;
        Assert.Equal(AccountTokenIssuer.Issuer, accessPayload.GetProperty("iss").GetString());
        Assert.Equal("token", accessPayload.GetProperty("typ").GetString());
        Assert.Equal(set.Subject.NintendoAccountId, accessPayload.GetProperty("sub").GetString());
        Assert.Equal("6ffd70c434d303c8", accessPayload.GetProperty("aud").GetString());
        Assert.Equal(set.Subject.AccountId.Value.ToString("x16"), accessPayload.GetProperty("runx:aid").GetString());

        var id = JsonWebToken.Parse(set.IdToken.Token);
        var idPayload = id.Payload;
        Assert.Equal(context.Keys.AccountsKid, id.Header.GetProperty("kid").GetString());
        Assert.Equal(set.Subject.NintendoAccountId, idPayload.GetProperty("sub").GetString());
        Assert.Equal("nonce-456", idPayload.GetProperty("nonce").GetString());
        Assert.Equal(AccountTokenIssuer.IdTokenType, idPayload.GetProperty("typ").GetString());
        Assert.Equal(ConsoleProfile.Country, idPayload.GetProperty("country").GetString());
        // at_hash: первые 16 байт SHA-256 от токена доступа в base64url.
        Assert.Equal(
            context.Digest.Sha256(Encoding.ASCII.GetBytes(set.AccessToken.Token))[..16],
            Base64Url.DecodeFromChars(idPayload.GetProperty("at_hash").GetString()!));

        // Токены обновления и сессии самодостаточные: подписаны, без адреса набора ключей.
        var refresh = JsonWebToken.Parse(set.RefreshToken);
        Assert.Equal("na_refresh", refresh.Payload.GetProperty("typ").GetString());
        Assert.False(refresh.Header.TryGetProperty("jku", out _));
        Assert.Equal(AccountTokenIssuer.CredentialLifetime.TotalSeconds, refresh.Payload.GetProperty("exp").GetInt64() - refresh.Payload.GetProperty("iat").GetInt64());
        var session = JsonWebToken.Parse(set.SessionToken);
        Assert.Equal("session_token", session.Payload.GetProperty("typ").GetString());
    }

    [Fact]
    public async Task RefreshToken_AndSessionToken_AreExchangedRepeatedly()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync();
        var set = (await context.TokenService.ExchangeAsync(AccountTokenGrant.AuthorizationCode, await context.SignInForCodeAsync(), RedirectUri, null, CancellationToken.None)).Tokens!;

        var firstRefresh = (await context.TokenService.ExchangeAsync(AccountTokenGrant.RefreshToken, set.RefreshToken, null, null, CancellationToken.None)).Tokens!;
        context.Clock.Advance(TimeSpan.FromMinutes(15));
        var secondRefresh = (await context.TokenService.ExchangeAsync(AccountTokenGrant.RefreshToken, set.RefreshToken, null, "openid napps", CancellationToken.None)).Tokens!;
        var session = (await context.TokenService.ExchangeAsync(AccountTokenGrant.SessionToken, set.SessionToken, null, null, CancellationToken.None)).Tokens!;

        // Тот же токен обновления и сессии возвращается консоли: ей не нужно заменять сохранённые значения.
        Assert.Equal(set.RefreshToken, firstRefresh.RefreshToken);
        Assert.Equal(set.RefreshToken, secondRefresh.RefreshToken);
        Assert.Equal(set.SessionToken, session.SessionToken);
        Assert.Equal("openid napps", secondRefresh.Scope);
        Assert.Equal(account.Id, session.Subject.AccountId);
        Assert.NotEqual(firstRefresh.AccessToken.Token, secondRefresh.AccessToken.Token);
        Assert.Equal(context.Clock.UtcNow.ToUnixTimeSeconds() + 900, ConsoleAccountsTestContext.Payload(secondRefresh.AccessToken.Token).GetProperty("exp").GetInt64());
    }

    [Fact]
    public async Task RefreshToken_ExpiresAfterCredentialLifetime()
    {
        using var context = ConsoleAccountsTestContext.Create();
        await context.RegisterAsync();
        var set = (await context.TokenService.ExchangeAsync(AccountTokenGrant.AuthorizationCode, await context.SignInForCodeAsync(), RedirectUri, null, CancellationToken.None)).Tokens!;

        context.Clock.Advance(AccountTokenIssuer.CredentialLifetime);

        Assert.Equal(AccountTokenStatus.InvalidGrant, (await context.TokenService.ExchangeAsync(AccountTokenGrant.RefreshToken, set.RefreshToken, null, null, CancellationToken.None)).Status);
        Assert.Equal(AccountTokenStatus.InvalidGrant, (await context.TokenService.ExchangeAsync(AccountTokenGrant.SessionToken, set.SessionToken, null, null, CancellationToken.None)).Status);
    }

    [Fact]
    public async Task ForeignRefreshAndSessionTokens_AreRejected()
    {
        using var context = ConsoleAccountsTestContext.Create();
        await context.RegisterAsync();
        using var other = TestTokenKey.CreateSigner();
        var subject = context.SubjectFor(new AccountId(7));
        var claims = new AccountCredentialClaims(
            AccountTokenIssuer.Issuer, subject.NintendoAccountId, "6ffd70c434d303c8", 1_900_000_000, 1_800_000_000, "id", AccountTokenIssuer.RefreshTokenType, null, subject.AccountIdHex);

        // Токен с правильной полезной нагрузкой, но подписанный другим ключом, RunX не принимает.
        var foreign = new JwtWriter(other).Write(claims);
        Assert.Equal(AccountTokenStatus.InvalidGrant, (await context.TokenService.ExchangeAsync(AccountTokenGrant.RefreshToken, foreign.Compact, null, null, CancellationToken.None)).Status);
        Assert.Equal(AccountTokenStatus.InvalidGrant, (await context.TokenService.ExchangeAsync(AccountTokenGrant.RefreshToken, "opaque-nintendo-refresh-token", null, null, CancellationToken.None)).Status);
        Assert.Equal(AccountTokenStatus.InvalidGrant, (await context.TokenService.ExchangeAsync(AccountTokenGrant.SessionToken, "opaque-nintendo-session-token", null, null, CancellationToken.None)).Status);

        // Токен обновления не подходит для обмена по токену сессии.
        var set = (await context.TokenService.ExchangeAsync(AccountTokenGrant.AuthorizationCode, await context.SignInForCodeAsync(), RedirectUri, null, CancellationToken.None)).Tokens!;
        Assert.Equal(AccountTokenStatus.InvalidGrant, (await context.TokenService.ExchangeAsync(AccountTokenGrant.SessionToken, set.RefreshToken, null, null, CancellationToken.None)).Status);
    }

    [Fact]
    public async Task SessionTokenEndpoint_DoesNotConsumeCode()
    {
        using var context = ConsoleAccountsTestContext.Create();
        await context.RegisterAsync();
        var code = await context.SignInForCodeAsync();

        var sessionToken = await context.TokenService.ExchangeSessionTokenAsync(code, null, CancellationToken.None);
        var again = await context.TokenService.ExchangeSessionTokenAsync(code, null, CancellationToken.None);
        var exchange = await context.TokenService.ExchangeAsync(AccountTokenGrant.AuthorizationCode, code, RedirectUri, null, CancellationToken.None);

        Assert.NotNull(sessionToken);
        Assert.Equal(sessionToken, again);
        Assert.Equal(AccountTokenStatus.Ok, exchange.Status);
        Assert.Equal(sessionToken, exchange.Tokens!.SessionToken);
        Assert.Null(await context.TokenService.ExchangeSessionTokenAsync("unknown", null, CancellationToken.None));
    }

    [Fact]
    public async Task Exchange_RejectsUnavailableAccount()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync();
        var code = await context.SignInForCodeAsync();
        context.Directory.MakeUnavailable(account.Id);

        Assert.Equal(AccountTokenStatus.InvalidGrant, (await context.TokenService.ExchangeAsync(AccountTokenGrant.AuthorizationCode, code, RedirectUri, null, CancellationToken.None)).Status);
    }

    [Fact]
    public void GrantTypes_AreParsed()
    {
        Assert.Equal(AccountTokenGrant.AuthorizationCode, AccountGrantTypes.Parse("authorization_code"));
        Assert.Equal(AccountTokenGrant.RefreshToken, AccountGrantTypes.Parse("refresh_token"));
        Assert.Equal(AccountTokenGrant.SessionToken, AccountGrantTypes.Parse("urn:ietf:params:oauth:grant-type:jwt-bearer-session-token"));
        Assert.Throws<FormatException>(() => AccountGrantTypes.Parse("password"));
    }
}
