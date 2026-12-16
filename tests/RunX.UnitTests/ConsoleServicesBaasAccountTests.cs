using RunX.ConsoleServices;
using RunX.ConsoleServices.Adapters;
using RunX.ConsoleServices.Domain;
using RunX.Identity.Domain;
using RunX.UnitTests.Support.ConsoleServices;

namespace RunX.UnitTests;

/// <summary>
/// Аккаунты устройства на сервере аккаунтов консоли: создание возвращает пароль один
/// раз, вход по выданному аккаунту даёт полный объект пользователя и токены, чужой
/// аккаунт устройства отклоняется, привязка переносит аккаунт устройства к постоянному
/// пользователю аккаунта RunX.
/// </summary>
public sealed class ConsoleServicesBaasAccountTests
{
    [Fact]
    public async Task CreateUser_ReturnsDeviceAccountWithPasswordOnce()
    {
        using var context = ConsoleAccountsTestContext.Create();

        var created = await context.BaasUsers.CreateUserAsync(CancellationToken.None);

        Assert.Matches("^[0-9a-f]{16}$", created.User.Id);
        Assert.Matches("^[0-9a-f]{16}$", created.DeviceAccountId);
        Assert.Matches("^[A-Za-z0-9]{40}$", created.DevicePassword);
        Assert.Equal([created.DeviceAccountId], created.User.DeviceAccountIds);
        Assert.False(created.User.IsLinked);

        // В хранилище остаётся только хеш пароля.
        var stored = await context.BaasStore.FindDeviceAccountAsync(created.DeviceAccountId, CancellationToken.None);
        Assert.NotNull(stored);
        Assert.Equal(64, stored.PasswordHash.Length);
        Assert.DoesNotContain(created.DevicePassword, stored.PasswordHash, StringComparison.Ordinal);
        Assert.Equal(created.User.Id, stored.UserId);

        // В последующих ответах пароля нет: он показывается один раз.
        var document = await context.BaasUsers.DocumentAsync(created.User, CancellationToken.None);
        var account = Assert.IsType<Dictionary<string, object>>(Assert.Single((IEnumerable<object>)document["deviceAccounts"]));
        Assert.Equal(created.DeviceAccountId, account["id"]);
        Assert.False(account.ContainsKey("password"));
    }

    [Fact]
    public async Task CreateUser_GeneratesDifferentIdentifiers()
    {
        using var context = ConsoleAccountsTestContext.Create();

        var first = await context.BaasUsers.CreateUserAsync(CancellationToken.None);
        var second = await context.BaasUsers.CreateUserAsync(CancellationToken.None);

        Assert.NotEqual(first.User.Id, second.User.Id);
        Assert.NotEqual(first.DeviceAccountId, second.DeviceAccountId);
        Assert.NotEqual(first.DevicePassword, second.DevicePassword);
        Assert.Equal(2, context.BaasStore.UserCount);
        Assert.Equal(2, context.BaasStore.DeviceCount);
    }

    [Fact]
    public async Task Login_WithIssuedDeviceAccount_ReturnsTokensAndFullUser()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var created = await context.BaasUsers.CreateUserAsync(CancellationToken.None);

        var result = await context.BaasLogins.LoginAsync(created.DeviceAccountId, created.DevicePassword, null, CancellationToken.None);

        Assert.True(result.IsSuccess, $"Вход отклонён: {result.Status}.");
        Assert.Equal(created.User.Id, result.User!["id"]);
        Assert.Equal(string.Empty, result.User["nickname"]);
        Assert.Empty((Dictionary<string, object>)result.User["links"]);
        var device = Assert.IsType<Dictionary<string, object>>(Assert.Single((IEnumerable<object>)result.User["deviceAccounts"]));
        Assert.Equal(created.DeviceAccountId, device["id"]);

        // Полный объект без presence и summary: с ними консоль отклоняет ответ входа.
        var expected = new[]
        {
            "id", "etag", "nickname", "nicknameUpdatedAt", "country", "birthday", "thumbnailUrl", "thumbnail2Url",
            "thumbnailUploadedAt", "deviceAccounts", "links", "permissions", "extras", "deleted", "blocksUpdatedAt",
            "friendsUpdatedAt", "createdAt", "updatedAt",
        };
        Assert.Equal(expected, result.User!.Keys.ToArray());
        Assert.Equal("0000-00-00", result.User["birthday"]);
        Assert.Equal(["self", "favoriteFriends", "friends", "foaf", "everyone"], ((Dictionary<string, object>)result.User["extras"]).Keys);

        var access = ConsoleAccountsTestContext.Payload(result.AccessToken!.Token);
        Assert.Equal(created.User.Id, access.GetProperty("sub").GetString());
        Assert.Equal(created.DeviceAccountId, access.GetProperty("bs:did").GetString());
        var id = ConsoleAccountsTestContext.Payload(result.IdToken!.Token);
        Assert.Equal("id_token", id.GetProperty("typ").GetString());
        Assert.Equal(created.DeviceAccountId, id.GetProperty("bs:did").GetString());
        Assert.False(id.TryGetProperty("nintendo", out _));
    }

    [Fact]
    public async Task Login_UnknownDeviceAccount_IsAdoptedWithPresentedPassword()
    {
        using var context = ConsoleAccountsTestContext.Create();

        var first = await context.BaasLogins.LoginAsync("0123456789abcdef", "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", null, CancellationToken.None);
        var second = await context.BaasLogins.LoginAsync("0123456789abcdef", "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", null, CancellationToken.None);
        var wrong = await context.BaasLogins.LoginAsync("0123456789abcdef", "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb", null, CancellationToken.None);

        Assert.True(first.IsSuccess, $"Вход отклонён: {first.Status}.");
        Assert.Equal(first.User!["id"], second.User!["id"]);
        Assert.Equal(BaasLoginStatus.UnknownDeviceAccount, wrong.Status);
    }

    [Fact]
    public async Task Login_WrongPassword_IsRejected()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var created = await context.BaasUsers.CreateUserAsync(CancellationToken.None);

        var result = await context.BaasLogins.LoginAsync(created.DeviceAccountId, "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb", null, CancellationToken.None);

        Assert.Equal(BaasLoginStatus.UnknownDeviceAccount, result.Status);
    }

    [Fact]
    public async Task Login_MalformedIdentifiers_AreRejected()
    {
        using var context = ConsoleAccountsTestContext.Create();

        Assert.Equal(BaasLoginStatus.UnknownDeviceAccount, (await context.BaasLogins.LoginAsync("not-hex", "x", null, CancellationToken.None)).Status);
        Assert.Equal(BaasLoginStatus.UnknownDeviceAccount, (await context.BaasLogins.LoginAsync(string.Empty, "x", null, CancellationToken.None)).Status);
    }

    [Fact]
    public async Task Login_WithApplicationToken_CopiesApplicationClaimsIntoIdToken()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var created = await context.BaasUsers.CreateUserAsync(CancellationToken.None);
        var application = context.Aauth.IssueApplicationToken("0100abcdef012345", "00010000");

        var result = await context.BaasLogins.LoginAsync(created.DeviceAccountId, created.DevicePassword, application.Token, CancellationToken.None);

        Assert.True(result.IsSuccess, $"Вход отклонён: {result.Status}.");
        var nintendo = ConsoleAccountsTestContext.Payload(result.IdToken!.Token).GetProperty("nintendo");
        Assert.Equal("0100abcdef012345", nintendo.GetProperty("ai").GetString());
        Assert.Equal("00010000", nintendo.GetProperty("av").GetString());
    }

    [Fact]
    public async Task Login_WithBrokenApplicationToken_IsRejected()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var created = await context.BaasUsers.CreateUserAsync(CancellationToken.None);

        var result = await context.BaasLogins.LoginAsync(created.DeviceAccountId, created.DevicePassword, "broken", CancellationToken.None);

        Assert.Equal(BaasLoginStatus.InvalidApplicationToken, result.Status);
    }

    [Fact]
    public async Task Federate_MovesDeviceAccountToPermanentUserOfRunXAccount()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync();
        var created = await context.BaasUsers.CreateUserAsync(CancellationToken.None);
        var idToken = context.TokenIssuer.IssueIdToken(context.SubjectOf(account), "access").Token;

        var result = await context.BaasLogins.FederateAsync(created.DeviceAccountId, created.DevicePassword, "nintendoAccount", idToken, null, CancellationToken.None);

        Assert.True(result.IsSuccess, $"Привязка отклонена: {result.Status}.");
        var permanentId = ConsoleAccountIds.BaasUserId(account.Id, context.Digest);
        Assert.Equal(permanentId, result.User!["id"]);
        Assert.Equal(account.Nickname.Display, result.User["nickname"]);
        var links = (Dictionary<string, object>)result.User["links"];
        Assert.Equal(ConsoleAccountIds.NintendoAccountId(account.Id, context.Digest), ((Dictionary<string, object>)links["nintendoAccount"])["id"]);
        Assert.Matches("^[0-9]{12}$", (string)((Dictionary<string, object>)links["friendCode"])["id"]);

        // Временный пользователь удалён, аккаунт устройства относится к постоянному.
        Assert.Null(await context.BaasStore.FindUserAsync(created.User.Id, CancellationToken.None));
        Assert.Equal(permanentId, (await context.BaasStore.FindDeviceAccountAsync(created.DeviceAccountId, CancellationToken.None))!.UserId);

        // Повторная привязка того же аккаунта не создаёт второго пользователя.
        var again = await context.BaasLogins.FederateAsync(created.DeviceAccountId, created.DevicePassword, "nintendoAccount", idToken, null, CancellationToken.None);
        Assert.True(again.IsSuccess, $"Повторная привязка отклонена: {again.Status}.");
        Assert.Equal(1, context.BaasStore.UserCount);
    }

    [Fact]
    public async Task Federate_ThenLoginByDeviceAccount_ReturnsRunXNickname()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync("RunXPlayer");
        var created = await context.BaasUsers.CreateUserAsync(CancellationToken.None);
        await context.BaasLogins.FederateAsync(
            created.DeviceAccountId, created.DevicePassword, "nintendoAccount",
            context.TokenIssuer.IssueIdToken(context.SubjectOf(account), "access").Token, null, CancellationToken.None);

        var login = await context.BaasLogins.LoginAsync(created.DeviceAccountId, created.DevicePassword, null, CancellationToken.None);

        Assert.True(login.IsSuccess, $"Вход отклонён: {login.Status}.");
        Assert.Equal(ConsoleAccountIds.BaasUserId(account.Id, context.Digest), login.User!["id"]);
        Assert.Equal("RunXPlayer", login.User["nickname"]);
        Assert.Equal(ConsoleAvatar.SmallUrl, login.User["thumbnailUrl"]);
    }

    [Fact]
    public async Task Federate_RejectsForeignOrForgedIdToken()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var created = await context.BaasUsers.CreateUserAsync(CancellationToken.None);
        using var other = TestTokenKey.CreateSigner();

        // Токен, выданный настоящим сервером: другой ключ и полезная нагрузка без сведений об аккаунте RunX.
        var foreign = new JwtWriter(other).Write(AccountTokenIssuer.KeysUrl, "nintendo-kid", new Dictionary<string, object>
        {
            ["iss"] = AccountTokenIssuer.Issuer,
            ["sub"] = "5a4b3c2d1e0f9876",
            ["aud"] = "6ffd70c434d303c8",
            ["exp"] = 1_900_000_000L,
        });

        // Полезная нагрузка со внутренним идентификатором, у которого нет аккаунта RunX.
        var forged = new JwtWriter(context.Signer).Write(AccountTokenIssuer.KeysUrl, context.Keys.AccountsKid, TokenPayloadOf(43));

        Assert.Equal(BaasLoginStatus.InvalidIdToken, (await context.BaasLogins.FederateAsync(created.DeviceAccountId, created.DevicePassword, "nintendoAccount", foreign.Compact, null, CancellationToken.None)).Status);
        Assert.Equal(BaasLoginStatus.InvalidIdToken, (await context.BaasLogins.FederateAsync(created.DeviceAccountId, created.DevicePassword, "nintendoAccount", forged.Compact, null, CancellationToken.None)).Status);
        Assert.Equal(BaasLoginStatus.InvalidIdToken, (await context.BaasLogins.FederateAsync(created.DeviceAccountId, created.DevicePassword, "nintendoAccount", "garbage", null, CancellationToken.None)).Status);
        Assert.Equal(BaasLoginStatus.InvalidIdentityProvider, (await context.BaasLogins.FederateAsync(created.DeviceAccountId, created.DevicePassword, "google", "x", null, CancellationToken.None)).Status);
    }

    [Fact]
    public async Task Federate_CanKeepUserIdCreatedByConsole()
    {
        using var context = ConsoleAccountsTestContext.Create(new ConsoleServicesOptions { FederationKeepsUserId = true });
        var account = await context.RegisterAsync();
        var created = await context.BaasUsers.CreateUserAsync(CancellationToken.None);

        var result = await context.BaasLogins.FederateAsync(
            created.DeviceAccountId, created.DevicePassword, "nintendoAccount",
            context.TokenIssuer.IssueIdToken(context.SubjectOf(account), "access").Token, null, CancellationToken.None);

        Assert.True(result.IsSuccess, $"Привязка отклонена: {result.Status}.");
        Assert.Equal(created.User.Id, result.User!["id"]);
        Assert.NotNull((await context.BaasStore.FindUserAsync(created.User.Id, CancellationToken.None))!.AccountId);
    }

    [Fact]
    public async Task Login_AndFederate_RejectUnavailableRunXAccount()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync();
        var created = await context.BaasUsers.CreateUserAsync(CancellationToken.None);
        var idToken = context.TokenIssuer.IssueIdToken(context.SubjectOf(account), "access").Token;
        await context.BaasLogins.FederateAsync(created.DeviceAccountId, created.DevicePassword, "nintendoAccount", idToken, null, CancellationToken.None);
        context.Directory.MakeUnavailable(account.Id);

        Assert.Equal(BaasLoginStatus.UnavailableAccount, (await context.BaasLogins.LoginAsync(created.DeviceAccountId, created.DevicePassword, null, CancellationToken.None)).Status);
        Assert.Equal(BaasLoginStatus.InvalidIdToken, (await context.BaasLogins.FederateAsync(created.DeviceAccountId, created.DevicePassword, "nintendoAccount", idToken, null, CancellationToken.None)).Status);
    }

    // Полезная нагрузка со внутренним идентификатором, для которого выведен совпадающий идентификатор консоли.
    private static Dictionary<string, object> TokenPayloadOf(ulong accountId)
    {
        var id = new AccountId(accountId);
        return new Dictionary<string, object>
        {
            ["iss"] = AccountTokenIssuer.Issuer,
            ["sub"] = ConsoleAccountIds.NintendoAccountId(id, new SystemConsoleDigest()),
            ["aud"] = "6ffd70c434d303c8",
            ["exp"] = 1_900_000_000L,
            ["runx:aid"] = id.Value.ToString("x16"),
        };
    }
}
