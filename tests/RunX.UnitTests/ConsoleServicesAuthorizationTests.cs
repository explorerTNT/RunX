using RunX.ConsoleServices.Domain;
using RunX.UnitTests.Support.ConsoleServices;

namespace RunX.UnitTests;

/// <summary>
/// Вход и регистрация аккаунта RunX на странице входа консоли: верные реквизиты дают код,
/// привязанный к состоянию и адресу возврата; неверный пароль и неизвестный ник дают одно
/// сообщение; ошибки регистрации и пароли, которые не совпадают, описаны словами.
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
