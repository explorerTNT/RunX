using System.Buffers.Text;
using RunX.ConsoleServices.Domain;
using RunX.UnitTests.Support.ConsoleServices;

namespace RunX.UnitTests;

/// <summary>
/// Вход и регистрация аккаунта RunX на странице входа консоли и единый вход по токену
/// доступа: верные реквизиты дают код, привязанный к состоянию и адресу возврата; неверный
/// пароль и неизвестный ник дают одно сообщение; ошибки регистрации и пароли, которые
/// не совпадают, описаны словами; код единого входа привязан к клиенту аппарата.
/// </summary>
public sealed class ConsoleServicesAuthorizationTests
{
    [Fact]
    public async Task SignIn_WithValidCredentials_IssuesCodeBoundToRequest()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync();
        var request = ConsoleAccountsTestContext.Request(state: "st-9");

        var result = await context.Authorizations.SignInAsync(request, "player", ConsoleAccountsTestContext.Password, CancellationToken.None);

        Assert.True(result.Granted, result.Error);
        Assert.Matches("^[A-Za-z0-9_-]{43}$", result.CodeValue!);
        var stored = await context.CodeStore.FindAsync(HashOf(context, result.CodeValue!), CancellationToken.None);
        Assert.NotNull(stored);
        Assert.Equal(account.Id, stored.Subject.AccountId);
        Assert.Equal("st-9", stored.State);
        Assert.Equal(request.RedirectUri, stored.RedirectUri);
        Assert.Equal("nonce-456", stored.Subject.Nonce);
        Assert.Equal(context.Clock.UtcNow.AddMinutes(10), stored.ExpiresAt);
        Assert.DoesNotContain(result.CodeValue!, stored.CodeHash, StringComparison.Ordinal);
    }

    // Хеш значения кода, по которому он хранится.
    private static string HashOf(ConsoleAccountsTestContext context, string code) =>
        Convert.ToHexStringLower(context.Digest.Sha256(System.Text.Encoding.UTF8.GetBytes(code)));

    [Theory]
    [InlineData("Player", "wrong-password-123")]
    [InlineData("nobody", ConsoleAccountsTestContext.Password)]
    [InlineData("", ConsoleAccountsTestContext.Password)]
    [InlineData("Player", "")]
    public async Task SignIn_WithWrongCredentials_GivesSameMessageWithoutCode(string nickname, string password)
    {
        using var context = ConsoleAccountsTestContext.Create();
        await context.RegisterAsync();

        var result = await context.Authorizations.SignInAsync(ConsoleAccountsTestContext.Request(), nickname, password, CancellationToken.None);

        Assert.False(result.Granted);
        Assert.Equal(AccountAuthorizationService.InvalidCredentialsMessage, result.Error);
        Assert.Null(result.Code);
        Assert.Null(result.CodeValue);
        Assert.Equal(0, context.CodeStore.Count);
    }

    [Fact]
    public async Task SignIn_ForDisabledAccount_DoesNotRevealStatus()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync();
        Assert.True((await context.Identity.AccountStatus.DisableAsync(account.Id, CancellationToken.None)).IsSuccess);

        var result = await context.Authorizations.SignInAsync(ConsoleAccountsTestContext.Request(), "Player", ConsoleAccountsTestContext.Password, CancellationToken.None);

        // Отключённый аккаунт не получает код; причина описана иначе, чем неверный пароль.
        Assert.False(result.Granted);
        Assert.Equal(AccountAuthorizationService.UnavailableAccountMessage, result.Error);
    }

    [Fact]
    public async Task Register_CreatesAccountAndIssuesCode()
    {
        using var context = ConsoleAccountsTestContext.Create();

        var result = await context.Authorizations.RegisterAsync(
            ConsoleAccountsTestContext.Request(), "NewPlayer", ConsoleAccountsTestContext.Password, ConsoleAccountsTestContext.Password, CancellationToken.None);

        Assert.True(result.Granted, result.Error);
        var stored = await context.CodeStore.FindAsync(HashOf(context, result.CodeValue!), CancellationToken.None);
        Assert.NotNull(stored);
        Assert.Equal("6ffd70c434d303c8", stored.Subject.ClientId);

        // Аккаунт создан в Identity: вход по заданному паролю проходит.
        var signIn = await context.Authorizations.SignInAsync(ConsoleAccountsTestContext.Request(), "NewPlayer", ConsoleAccountsTestContext.Password, CancellationToken.None);
        Assert.True(signIn.Granted, signIn.Error);
    }

    [Fact]
    public async Task Register_RejectsMismatchedRepeatAndTakenNickname()
    {
        using var context = ConsoleAccountsTestContext.Create();
        await context.RegisterAsync("Taken");

        var mismatch = await context.Authorizations.RegisterAsync(ConsoleAccountsTestContext.Request(), "Fresh", ConsoleAccountsTestContext.Password, "other", CancellationToken.None);
        var taken = await context.Authorizations.RegisterAsync(ConsoleAccountsTestContext.Request(), "taken", ConsoleAccountsTestContext.Password, ConsoleAccountsTestContext.Password, CancellationToken.None);
        var weak = await context.Authorizations.RegisterAsync(ConsoleAccountsTestContext.Request(), "Fresh", "short", "short", CancellationToken.None);
        var invalidNickname = await context.Authorizations.RegisterAsync(ConsoleAccountsTestContext.Request(), "ник!", ConsoleAccountsTestContext.Password, ConsoleAccountsTestContext.Password, CancellationToken.None);

        Assert.Equal("Пароли не совпадают.", mismatch.Error);
        Assert.Equal("Этот ник уже занят.", taken.Error);
        Assert.Contains("Пароль не подходит", weak.Error, StringComparison.Ordinal);
        Assert.Contains("Ник не подходит", invalidNickname.Error, StringComparison.Ordinal);
        Assert.Equal(0, context.CodeStore.Count);
    }

    [Fact]
    public async Task Authorize_ByAccessToken_IssuesCodeForRequestedClient()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync();
        var request = AccountAuthorizationRequest.ParseSingleSignOn(
        [
            new KeyValuePair<string, string?>("client_id", "48d6d1f020427ad7"),
            new KeyValuePair<string, string?>("redirect_uri", "nintendo://e-license.nx.sys"),
            new KeyValuePair<string, string?>("state", "st-7"),
            new KeyValuePair<string, string?>("code_challenge", "challenge-value-0000000000000000"),
        ]);

        var result = await context.Authorizations.AuthorizeAsync(context.SubjectOf(account), request, CancellationToken.None);

        Assert.True(result.Granted, result.Error);
        var stored = await context.CodeStore.FindAsync(HashOf(context, result.CodeValue!), CancellationToken.None);
        Assert.NotNull(stored);
        // Код выдан для клиента из запроса аппарата, а не для клиента, чей токен предъявлен.
        Assert.Equal(account.Id, stored.Subject.AccountId);
        Assert.Equal("48d6d1f020427ad7", stored.Subject.ClientId);
        Assert.Equal("nintendo://e-license.nx.sys", stored.RedirectUri);
        Assert.Equal("st-7", stored.State);
        Assert.Equal("nx", stored.Scope);
    }

    [Fact]
    public async Task Authorize_ForDisabledAccount_DoesNotIssueCode()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync();
        context.Directory.MakeUnavailable(account.Id);
        var request = AccountAuthorizationRequest.ParseSingleSignOn(
        [
            new KeyValuePair<string, string?>("client_id", "c"),
            new KeyValuePair<string, string?>("redirect_uri", "nintendo://lhub.nx.sys"),
        ]);

        var result = await context.Authorizations.AuthorizeAsync(context.SubjectOf(account), request, CancellationToken.None);

        Assert.False(result.Granted);
        Assert.Equal(AccountAuthorizationService.UnavailableAccountMessage, result.Error);
        Assert.Equal(0, context.CodeStore.Count);
    }

    [Fact]
    public async Task Authorize_HybridResponse_IssuesIdTokenBoundToAccessTokenOfExchange()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync();
        var request = AccountAuthorizationRequest.ParseSingleSignOn(
        [
            new KeyValuePair<string, string?>("client_id", "e56201e414c97a10"),
            new KeyValuePair<string, string?>("redirect_uri", "nintendo://shop.nx.sys"),
            // Так консоль спрашивает для магазина: код и идентификатор, без страницы входа.
            new KeyValuePair<string, string?>("response_type", "code id_token"),
            new KeyValuePair<string, string?>("scope", "nxeshop"),
            new KeyValuePair<string, string?>("state", "st-8"),
            new KeyValuePair<string, string?>("nonce", "n-8"),
            new KeyValuePair<string, string?>("prompt", "none"),
        ]);
        Assert.True(request.ReturnsIdToken);

        var result = await context.Authorizations.AuthorizeAsync(context.SubjectOf(account), request, CancellationToken.None);

        Assert.True(result.Granted, result.Error);
        var identifier = ConsoleAccountsTestContext.Payload(result.IdToken!);
        Assert.Equal("e56201e414c97a10", identifier.GetProperty("aud").GetString());
        Assert.Equal("n-8", identifier.GetProperty("nonce").GetString());

        // Идентификатор гибридного ответа связан с кодом: c_hash это половина хеша значения кода.
        var expected = Base64Url.EncodeToString(
            context.Digest.Sha256(System.Text.Encoding.ASCII.GetBytes(result.CodeValue!)).AsSpan(0, 16));
        Assert.Equal(expected, identifier.GetProperty("c_hash").GetString());
        var stored = await context.CodeStore.FindAsync(HashOf(context, result.CodeValue!), CancellationToken.None);
        Assert.NotNull(stored);
        Assert.NotNull(stored.AccessToken);

        // Обмен кода возвращает тот же токен доступа: идентификатор обмена привязан к тому же хешу.
        var exchanged = await context.TokenService.ExchangeAsync(
            AccountTokenGrant.AuthorizationCode, result.CodeValue!, "nintendo://shop.nx.sys", null, CancellationToken.None);
        Assert.Equal(AccountTokenStatus.Ok, exchanged.Status);
        var tokens = exchanged.Tokens!;
        Assert.Equal(stored.AccessToken, tokens.AccessToken.Token);
        Assert.Equal(
            identifier.GetProperty("at_hash").GetString(),
            ConsoleAccountsTestContext.Payload(tokens.IdToken.Token).GetProperty("at_hash").GetString());
        Assert.True(tokens.AccessToken.ExpiresIn is > 0 and <= AccountTokenIssuer.AccessTokenLifetimeSeconds);

        // Идентификатор обмена не связан с кодом: код уже израсходован.
        Assert.False(ConsoleAccountsTestContext.Payload(tokens.IdToken.Token).TryGetProperty("c_hash", out _));

        // В обычном ответе (только код) идентификатора нет.
        var plain = await context.Authorizations.AuthorizeAsync(
            context.SubjectOf(account),
            AccountAuthorizationRequest.ParseSingleSignOn([
                new KeyValuePair<string, string?>("client_id", "c"),
                new KeyValuePair<string, string?>("redirect_uri", "nintendo://shop.nx.sys"),
            ]),
            CancellationToken.None);
        Assert.True(plain.Granted);
        Assert.Null(plain.IdToken);
    }

    [Fact]
    public void SingleSignOnRequest_AllowsMissingResponseTypeAndOnlyConsoleRedirect()
    {
        var minimal = AccountAuthorizationRequest.ParseSingleSignOn(
        [
            new KeyValuePair<string, string?>("client_id", "48d6d1f020427ad7"),
            new KeyValuePair<string, string?>("redirect_uri", "nintendo://e-license.nx.sys"),
            new KeyValuePair<string, string?>("state", "s-1"),
        ]);

        // Без типа ответа запрашивается код авторизации; права по умолчанию как у страницы входа.
        Assert.Equal(AccountAuthorizationRequest.CodeResponseType, minimal.ResponseType);
        Assert.Equal("nx", minimal.Scope);
        Assert.Equal("s-1", minimal.State);

        Assert.Throws<FormatException>(() => AccountAuthorizationRequest.ParseSingleSignOn(
        [
            new KeyValuePair<string, string?>("client_id", "c"),
            new KeyValuePair<string, string?>("redirect_uri", "nintendo://e-license.nx.sys"),
            new KeyValuePair<string, string?>("response_type", "token"),
        ]));
        Assert.Throws<FormatException>(() => AccountAuthorizationRequest.ParseSingleSignOn(
        [
            new KeyValuePair<string, string?>("client_id", "c"),
            new KeyValuePair<string, string?>("redirect_uri", "nintendo://shop.nx.sys"),
            new KeyValuePair<string, string?>("response_type", "id_token"),
        ]));
        Assert.Throws<FormatException>(() => AccountAuthorizationRequest.ParseSingleSignOn(
        [
            new KeyValuePair<string, string?>("client_id", "c"),
            new KeyValuePair<string, string?>("redirect_uri", "https://evil.example/"),
        ]));
        // Странице входа гибридный ответ не положен.
        Assert.Throws<FormatException>(() => AccountAuthorizationRequest.Parse(
        [
            new KeyValuePair<string, string?>("client_id", "c"),
            new KeyValuePair<string, string?>("redirect_uri", "nintendo://account.nx.sys"),
            new KeyValuePair<string, string?>("response_type", "code id_token"),
        ]));
        Assert.Throws<FormatException>(() => AccountAuthorizationRequest.ParseSingleSignOn(
        [
            new KeyValuePair<string, string?>("redirect_uri", "nintendo://e-license.nx.sys"),
        ]));
        Assert.Throws<FormatException>(() => AccountAuthorizationRequest.ParseSingleSignOn(
        [
            new KeyValuePair<string, string?>("client_id", "c"),
            new KeyValuePair<string, string?>("redirect_uri", "nintendo://e-license.nx.sys"),
            new KeyValuePair<string, string?>("password", "inject"),
        ]));

        // Для страницы входа тип ответа по-прежнему обязателен.
        Assert.Throws<FormatException>(() => AccountAuthorizationRequest.Parse(
        [
            new KeyValuePair<string, string?>("client_id", "c"),
            new KeyValuePair<string, string?>("redirect_uri", "nintendo://account.nx.sys"),
        ]));
    }

    [Fact]
    public void AuthorizationRequest_AcceptsOnlyNintendoRedirectScheme()
    {
        var valid = AccountAuthorizationRequest.Parse(
        [
            new KeyValuePair<string, string?>("client_id", "6ffd70c434d303c8"),
            new KeyValuePair<string, string?>("redirect_uri", "nintendo://account.nx.sys"),
            new KeyValuePair<string, string?>("response_type", "code"),
            new KeyValuePair<string, string?>("state", "s"),
        ]);

        Assert.Equal("nx", valid.Scope);
        Assert.Null(valid.Nonce);
        Assert.Equal("s", valid.State);

        Assert.Throws<FormatException>(() => AccountAuthorizationRequest.Parse(
        [
            new KeyValuePair<string, string?>("client_id", "c"),
            new KeyValuePair<string, string?>("redirect_uri", "https://evil.example/"),
            new KeyValuePair<string, string?>("response_type", "code"),
        ]));
        Assert.Throws<FormatException>(() => AccountAuthorizationRequest.Parse(
        [
            new KeyValuePair<string, string?>("client_id", "c"),
            new KeyValuePair<string, string?>("redirect_uri", "nintendo://account.nx.sys"),
            new KeyValuePair<string, string?>("response_type", "token"),
        ]));
        Assert.Throws<FormatException>(() => AccountAuthorizationRequest.Parse(
        [
            new KeyValuePair<string, string?>("redirect_uri", "nintendo://account.nx.sys"),
            new KeyValuePair<string, string?>("response_type", "code"),
        ]));
        Assert.Throws<FormatException>(() => AccountAuthorizationRequest.Parse(
        [
            new KeyValuePair<string, string?>("client_id", "c"),
            new KeyValuePair<string, string?>("redirect_uri", "nintendo://account.nx.sys"),
            new KeyValuePair<string, string?>("response_type", "code"),
            new KeyValuePair<string, string?>("password", "inject"),
        ]));
    }
}
