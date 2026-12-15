using System.Security.Cryptography;
using System.Text;
using RunX.Identity.Domain;
using RunX.Identity.Ports;
using RunX.UnitTests.Support.Identity;

namespace RunX.UnitTests;

/// <summary>
/// Сценарий входа: токен и сессия, единая ошибка для неизвестного ника и неверного пароля,
/// проверка состояния аккаунта после пароля, пересчёт устаревшего хеша.
/// </summary>
public class IdentitySignInTests
{
    [Fact]
    public async Task SignIn_ReturnsAccountSessionAndToken()
    {
        var context = IdentityTestContext.Create();
        var registered = await context.RegisterAsync("Player");

        var result = await context.Services.SignIn.SignInAsync("Player", IdentityTestContext.Password, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(registered, result.Value.Account);
        var granted = result.Value.Session;
        Assert.Equal(SessionKind.User, granted.Token.Kind);
        Assert.StartsWith("u.", granted.Token.Value);
        Assert.Equal(AccessToken.Length, granted.Token.Value.Length);
        Assert.Equal(granted.Token.Value, result.Value.Session.Token.Value);

        var session = granted.Session;
        Assert.NotEqual(0ul, session.Id);
        Assert.Equal(registered.Id, session.AccountId);
        Assert.Equal(SessionKind.User, session.Kind);
        Assert.Equal(ManualIdentityClock.Start, session.CreatedAt);
        Assert.Equal(ManualIdentityClock.Start.AddDays(30), session.ExpiresAt);
        Assert.Equal(ManualIdentityClock.Start, session.LastActivityAt);
        Assert.Null(session.RevokedAt);

        // В хранилище только хеш токена, а не сам токен.
        var stored = Assert.Single(context.Sessions.Sessions);
        var expectedHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(granted.Token.Value))).ToLowerInvariant();
        Assert.Equal(expectedHash, stored.TokenHash);
        Assert.DoesNotContain(granted.Token.Value, stored.TokenHash);

        var audit = Assert.Single(context.Audit.Events, e => e.Kind == IdentityAuditKind.SignInSucceeded);
        Assert.Equal(registered.Id, audit.AccountId);
        Assert.Equal(SessionKind.User, audit.SessionKind);
        Assert.Equal(session.Id, audit.SessionId);
    }

    [Fact]
    public async Task SignIn_FindsNicknameIgnoringCase()
    {
        var context = IdentityTestContext.Create();
        await context.RegisterAsync("Player");

        var result = await context.Services.SignIn.SignInAsync("PLAYER", IdentityTestContext.Password, CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task SignIn_WrongPassword_SameErrorAsUnknownNickname()
    {
        var context = IdentityTestContext.Create();
        await context.RegisterAsync("Player");
        context.Hasher.VerifyCalls = 0;

        var wrong = await context.Services.SignIn.SignInAsync("Player", IdentityTestContext.OtherPassword, CancellationToken.None);
        var unknown = await context.Services.SignIn.SignInAsync("Nobody", IdentityTestContext.Password, CancellationToken.None);

        Assert.Equal(IdentityError.InvalidCredentials, wrong.Error);
        Assert.Equal(IdentityError.InvalidCredentials, unknown.Error);
        Assert.Empty(context.Sessions.Sessions);

        // Оба отказа выполняют одну проверку пароля по хешу с одними параметрами: работа сопоставима.
        var verified = context.Hasher.VerifiedHashes;
        Assert.Equal(2, context.Hasher.VerifyCalls);
        Assert.Equal(verified[0].Iterations, verified[1].Iterations);
        Assert.NotEqual(verified[0], verified[1]);

        var failures = context.Audit.Events.Where(e => e.Kind == IdentityAuditKind.SignInFailed).ToList();
        Assert.Equal(2, failures.Count);
        Assert.All(failures, e => Assert.Equal(IdentityError.InvalidCredentials, e.Error));
    }

    [Fact]
    public async Task SignIn_UnknownNickname_AuditHasNoAccount()
    {
        var context = IdentityTestContext.Create();

        var result = await context.Services.SignIn.SignInAsync("Nobody", IdentityTestContext.Password, CancellationToken.None);

        Assert.Equal(IdentityError.InvalidCredentials, result.Error);
        var audit = Assert.Single(context.Audit.Events);
        Assert.Equal(IdentityAuditKind.SignInFailed, audit.Kind);
        Assert.Null(audit.AccountId);
        Assert.Equal("Nobody", audit.Nickname!.Value.Display);
    }

    [Theory]
    [InlineData("x")]
    [InlineData("player with spaces")]
    [InlineData("игрок")]
    public async Task SignIn_InvalidNicknameFormat_TreatedAsUnknown(string nickname)
    {
        var context = IdentityTestContext.Create();
        await context.RegisterAsync("Player");

        var result = await context.Services.SignIn.SignInAsync(nickname, IdentityTestContext.Password, CancellationToken.None);

        // Отдельная ошибка для неправильной формы ника выдала бы, что аккаунтов с таким ником нет.
        Assert.Equal(IdentityError.InvalidCredentials, result.Error);
        Assert.Equal(1, context.Hasher.VerifyCalls);
    }

    [Fact]
    public async Task SignIn_DisabledAccount_RejectedWithAccountDisabled()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");
        Assert.True((await context.Services.AccountStatus.DisableAsync(account.Id, CancellationToken.None)).IsSuccess);
        context.Hasher.VerifyCalls = 0;

        var result = await context.Services.SignIn.SignInAsync("Player", IdentityTestContext.Password, CancellationToken.None);

        Assert.Equal(IdentityError.AccountDisabled, result.Error);
        Assert.Empty(context.Sessions.Sessions);
        // Состояние проверено после пароля: проверка пароля выполнена.
        Assert.Equal(1, context.Hasher.VerifyCalls);
        var audit = Assert.Single(context.Audit.Events, e => e.Kind == IdentityAuditKind.SignInFailed);
        Assert.Equal(account.Id, audit.AccountId);
        Assert.Equal(IdentityError.AccountDisabled, audit.Error);
    }

    [Fact]
    public async Task SignIn_DisabledAccount_WrongPassword_IsNotRevealed()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");
        await context.Services.AccountStatus.DisableAsync(account.Id, CancellationToken.None);

        var result = await context.Services.SignIn.SignInAsync("Player", IdentityTestContext.OtherPassword, CancellationToken.None);

        // Неверный пароль на отключённом аккаунте даёт ту же ошибку, что и неизвестный ник.
        Assert.Equal(IdentityError.InvalidCredentials, result.Error);
    }

    [Fact]
    public async Task SignIn_DeletedAccount_BehavesAsUnknown()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");
        await context.Services.AccountStatus.DeleteAsync(account.Id, CancellationToken.None);
        context.Hasher.VerifyCalls = 0;

        var result = await context.Services.SignIn.SignInAsync("Player", IdentityTestContext.Password, CancellationToken.None);

        // Хеш пароля стёрт при удалении: аккаунт неотличим от неизвестного, работа та же.
        Assert.Equal(IdentityError.InvalidCredentials, result.Error);
        Assert.Equal(1, context.Hasher.VerifyCalls);
    }

    [Fact]
    public async Task SignIn_DeletedAccountWithCredentialLeft_RejectedWithAccountDeleted()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");
        var credential = await context.Passwords.FindByAccountIdAsync(account.Id, CancellationToken.None);
        await context.Services.AccountStatus.DeleteAsync(account.Id, CancellationToken.None);
        // Повреждённое хранилище: хеш остался. Состояние всё равно проверяется после пароля.
        await context.Passwords.SaveAsync(credential!, CancellationToken.None);

        var result = await context.Services.SignIn.SignInAsync("Player", IdentityTestContext.Password, CancellationToken.None);

        Assert.Equal(IdentityError.AccountDeleted, result.Error);
        Assert.Empty(context.Sessions.Sessions);
    }

    [Fact]
    public async Task SignIn_RehashesPasswordWhenParametersOutdated()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");
        var original = await context.Passwords.FindByAccountIdAsync(account.Id, CancellationToken.None);
        Assert.Equal(IdentityOptions.MinPasswordIterations, original!.Hash.Iterations);
        context.RebuildServices(new IdentityOptions { PasswordIterations = IdentityOptions.MinPasswordIterations * 2 });

        var result = await context.Services.SignIn.SignInAsync("Player", IdentityTestContext.Password, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var rehashed = await context.Passwords.FindByAccountIdAsync(account.Id, CancellationToken.None);
        Assert.NotEqual(original.Hash, rehashed!.Hash);
        Assert.Equal(IdentityOptions.MinPasswordIterations * 2, rehashed.Hash.Iterations);
        // Сам пароль не менялся: время смены пароля сохраняется.
        Assert.Equal(original.ChangedAt, rehashed.ChangedAt);
        Assert.True(await context.Hasher.VerifyAsync(IdentityTestContext.Password, rehashed.Hash, CancellationToken.None));
    }

    [Fact]
    public async Task SignIn_IssuedTokenPassesValidation()
    {
        var context = IdentityTestContext.Create();
        var account = await context.RegisterAsync("Player");

        var token = await context.SignInAsync("Player");

        var validated = await context.Services.TokenValidator.ValidateAsync(token, CancellationToken.None);
        Assert.True(validated.IsSuccess);
        Assert.Equal(account.Id, validated.Value.Account.Id);
        Assert.Equal(SessionKind.User, validated.Value.Session.Kind);
    }

    [Fact]
    public async Task SignIn_DoesNotAllowDeviceKindForPassword()
    {
        var context = IdentityTestContext.Create();
        await context.RegisterAsync("Player");

        var token = await context.SignInAsync("Player");

        // Префикс вида сессии закреплён за входом по паролю.
        Assert.StartsWith("u.", token);
        Assert.Equal(SessionKind.User, AccessToken.Parse(token).Kind);
    }

    [Fact]
    public async Task SignIn_NullPassword_Throws()
    {
        var context = IdentityTestContext.Create();

        await Assert.ThrowsAsync<ArgumentNullException>(
            () => context.Services.SignIn.SignInAsync("Player", null!, CancellationToken.None));
    }
}
