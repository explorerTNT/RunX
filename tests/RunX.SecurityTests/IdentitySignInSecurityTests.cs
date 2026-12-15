using RunX.Identity.Domain;
using RunX.Identity.Ports;
using static RunX.SecurityTests.IdentitySecurityTestSupport;

namespace RunX.SecurityTests;

/// <summary>
/// Защита входа от раскрытия существования аккаунта: неизвестный ник и неверный пароль
/// дают одну ошибку и выполняют одну и ту же работу с хешем, поэтому время ответа сопоставимо.
/// </summary>
public class IdentitySignInSecurityTests
{
    [Fact]
    public async Task UnknownNickname_AndWrongPassword_ReturnSameError()
    {
        var stack = Create();
        await RegisterAsync(stack, "Player");

        var wrong = await stack.Services.SignIn.SignInAsync("Player", OtherPassword, CancellationToken.None);
        var unknown = await stack.Services.SignIn.SignInAsync("Nobody", Password, CancellationToken.None);
        var unknownWithWrong = await stack.Services.SignIn.SignInAsync("Nobody", OtherPassword, CancellationToken.None);

        Assert.Equal(IdentityError.InvalidCredentials, wrong.Error);
        Assert.Equal(IdentityError.InvalidCredentials, unknown.Error);
        Assert.Equal(IdentityError.InvalidCredentials, unknownWithWrong.Error);
        Assert.Equal(wrong.Error, unknown.Error);
        Assert.Equal(wrong.ToString(), unknown.ToString());
    }

    [Fact]
    public async Task UnknownNickname_AndWrongPassword_PerformSamePasswordHashingWork()
    {
        var stack = Create();
        var account = await RegisterAsync(stack, "Player");
        var credential = await stack.Store.FindByAccountIdAsync(account.Id, CancellationToken.None);
        stack.Hasher.VerifyCalls = 0;
        stack.Hasher.VerifiedHashes.Clear();

        await stack.Services.SignIn.SignInAsync("Player", OtherPassword, CancellationToken.None);
        var afterWrong = stack.Hasher.VerifyCalls;
        await stack.Services.SignIn.SignInAsync("Nobody", Password, CancellationToken.None);

        // Каждый отказ выполняет ровно одну проверку PBKDF2, и оба хеша несут одинаковые параметры.
        Assert.Equal(1, afterWrong);
        Assert.Equal(2, stack.Hasher.VerifyCalls);
        var wrongHash = stack.Hasher.VerifiedHashes[0];
        var dummyHash = stack.Hasher.VerifiedHashes[1];
        Assert.Equal(wrongHash.Iterations, dummyHash.Iterations);
        Assert.Equal(wrongHash.Salt.Length, dummyHash.Salt.Length);
        Assert.Equal(wrongHash.Hash.Length, dummyHash.Hash.Length);
        Assert.Equal(wrongHash.Algorithm, dummyHash.Algorithm);

        // Заготовленный хеш не является хешем чьего-либо пароля: он создан из случайной строки.
        Assert.NotEqual(credential!.Hash, dummyHash);
        Assert.False(await stack.Services.PasswordHasher.VerifyAsync(Password, dummyHash, CancellationToken.None));
        Assert.False(await stack.Services.PasswordHasher.VerifyAsync(OtherPassword, dummyHash, CancellationToken.None));
    }

    [Fact]
    public async Task UnknownNickname_PerformsHashingWorkEvenAfterManyAttempts()
    {
        var stack = Create();
        stack.Hasher.VerifyCalls = 0;

        for (var attempt = 0; attempt < 3; attempt++)
        {
            await stack.Services.SignIn.SignInAsync("Nobody", Password, CancellationToken.None);
        }

        // Работа не исчезает после первого отказа: заготовленный хеш используется каждый раз.
        Assert.Equal(3, stack.Hasher.VerifyCalls);
        Assert.All(stack.Hasher.VerifiedHashes, hash => Assert.Equal(stack.Hasher.VerifiedHashes[0], hash));
    }

    [Fact]
    public async Task MalformedNicknameInput_TreatedAsUnknownWithoutExceptions()
    {
        var stack = Create();
        await RegisterAsync(stack, "Player");
        stack.Hasher.VerifyCalls = 0;

        foreach (var nickname in new string?[] { null, string.Empty, "x", new string('a', 10_000), "Play\0er", " игрок " })
        {
            var result = await stack.Services.SignIn.SignInAsync(nickname!, Password, CancellationToken.None);

            Assert.Equal(IdentityError.InvalidCredentials, result.Error);
        }

        Assert.Equal(6, stack.Hasher.VerifyCalls);
        Assert.Single(await stack.Store.ListAsync(0, 10, CancellationToken.None));
    }

    [Fact]
    public async Task DeletedAccount_IsIndistinguishableFromUnknown()
    {
        var stack = Create();
        var account = await RegisterAsync(stack, "Player");
        await stack.Services.AccountStatus.DeleteAsync(account.Id, CancellationToken.None);
        stack.Hasher.VerifyCalls = 0;

        var deleted = await stack.Services.SignIn.SignInAsync("Player", Password, CancellationToken.None);
        var deletedWrong = await stack.Services.SignIn.SignInAsync("Player", OtherPassword, CancellationToken.None);

        Assert.Equal(IdentityError.InvalidCredentials, deleted.Error);
        Assert.Equal(IdentityError.InvalidCredentials, deletedWrong.Error);
        Assert.Equal(2, stack.Hasher.VerifyCalls);
    }

    [Fact]
    public async Task DisabledAccount_WrongPassword_IsNotRevealed()
    {
        var stack = Create();
        var account = await RegisterAsync(stack, "Player");
        await stack.Services.AccountStatus.DisableAsync(account.Id, CancellationToken.None);

        var wrong = await stack.Services.SignIn.SignInAsync("Player", OtherPassword, CancellationToken.None);
        var correct = await stack.Services.SignIn.SignInAsync("Player", Password, CancellationToken.None);

        // Состояние раскрывается только тому, кто знает пароль: проверка состояния идёт после пароля.
        Assert.Equal(IdentityError.InvalidCredentials, wrong.Error);
        Assert.Equal(IdentityError.AccountDisabled, correct.Error);
    }

    [Fact]
    public async Task FailedSignIn_CreatesNoSession()
    {
        var stack = Create();
        await RegisterAsync(stack, "Player");

        await stack.Services.SignIn.SignInAsync("Player", OtherPassword, CancellationToken.None);
        await stack.Services.SignIn.SignInAsync("Nobody", Password, CancellationToken.None);

        Assert.Empty(stack.Store.Sessions);
        Assert.DoesNotContain(stack.Audit.Events, audit => audit.Kind == IdentityAuditKind.SignInSucceeded);
    }

    [Fact]
    public async Task CaseVariantsOfNickname_DoNotBypassLookup()
    {
        var stack = Create();
        await RegisterAsync(stack, "Player");

        var upper = await stack.Services.SignIn.SignInAsync("PLAYER", Password, CancellationToken.None);
        var mixed = await stack.Services.SignIn.SignInAsync("pLaYeR", Password, CancellationToken.None);

        Assert.True(upper.IsSuccess);
        Assert.True(mixed.IsSuccess);
    }
}
