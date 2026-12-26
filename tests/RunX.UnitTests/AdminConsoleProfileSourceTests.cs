using System.Text.Json;
using RunX.Admin.Adapters.Accounts;
using RunX.Admin.Adapters.Consoles;
using RunX.Admin.Domain;
using RunX.Admin.Ports;
using RunX.ConsoleServices.Adapters;
using RunX.ConsoleServices.Domain;
using RunX.ConsoleServices.Ports;
using RunX.Identity.Adapters.Memory;
using RunX.UnitTests.Support.ConsoleServices;
using IdentityAccount = RunX.Identity.Domain.Account;
using AccountId = RunX.Identity.Domain.AccountId;
using Nickname = RunX.Identity.Domain.Nickname;

namespace RunX.UnitTests;

/// <summary>
/// Источник профилей консоли для панели над хранилищем пользователей BaaS: отдаёт привязку
/// к аккаунту RunX в форме идентификатора панели и времена, без внешних идентификаторов профиля;
/// страницы читаются по порядку. Отметка последнего обращения ставится на успешном входе и при
/// чтении профиля, обновляется не чаще раза в промежуток и не меняет ответ консоли.
/// </summary>
public sealed class AdminConsoleProfileSourceTests
{
    private static readonly AccountId Owner = new(0x5A5A5A5A5A5A5A5AUL);

    [Fact]
    public async Task List_MapsLinkedAndTemporaryProfilesWithoutExternalIdentifiers()
    {
        var store = new InMemoryBaasAccountStore();
        await store.TryAddUserAsync(BaasUser.CreateLinked("0123456789abcdef", Owner, "runx:na:0000000000000001", "SW-0000-0000-0000", ManualTimeProvider.Start), CancellationToken.None);
        await store.TryAddUserAsync(BaasUser.CreateDevice("aaaaaaaaaaaaaaaa", ManualTimeProvider.Start.AddDays(1)), CancellationToken.None);
        var source = new BaasConsoleProfileSource(store);

        var entries = await source.ListAsync(0, 10, CancellationToken.None);

        Assert.Equal(2, entries.Count);
        var linked = Assert.Single(entries, entry => entry.AccountId is not null);
        var temporary = Assert.Single(entries, entry => entry.AccountId is null);
        Assert.Equal(RunXAccountId.ToGuid(Owner.Value), linked.AccountId);
        Assert.Equal(ManualTimeProvider.Start, linked.CreatedAt);
        Assert.Equal(ManualTimeProvider.Start, linked.LastSeenAt);
        Assert.Equal(ManualTimeProvider.Start.AddDays(1), temporary.CreatedAt);

        // В записи нет внешних идентификаторов профиля, аккаунтов устройства и полей консоли: проверяем по составу типа.
        var properties = typeof(ConsoleProfileEntry).GetProperties().Select(property => property.Name).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(["AccountId", "CreatedAt", "LastSeenAt"], properties);
    }

    [Fact]
    public async Task List_FollowsPagesInIdentifierOrder()
    {
        var store = new InMemoryBaasAccountStore();
        foreach (var id in new[] { "000000000000000c", "000000000000000a", "000000000000000b" })
        {
            await store.TryAddUserAsync(BaasUser.CreateDevice(id, ManualTimeProvider.Start), CancellationToken.None);
        }

        var source = new BaasConsoleProfileSource(store);
        var first = await source.ListAsync(0, 2, CancellationToken.None);
        var second = await source.ListAsync(2, 2, CancellationToken.None);
        var beyond = await source.ListAsync(9, 2, CancellationToken.None);

        Assert.Equal(2, first.Count);
        Assert.Single(second);
        Assert.Empty(beyond);
        Assert.Equal(["000000000000000a", "000000000000000b", "000000000000000c"],
            (await store.ListUsersAsync(0, 10, CancellationToken.None)).Select(user => user.Id).ToArray());
    }

    [Fact]
    public void Touch_UpdatesLastSeenThrottledAndNeverBackwards()
    {
        var user = BaasUser.CreateDevice("0123456789abcdef", ManualTimeProvider.Start);

        var fresh = user.Touch(ManualTimeProvider.Start.AddSeconds(10));
        var later = user.Touch(ManualTimeProvider.Start.Add(BaasUser.LastSeenInterval + TimeSpan.FromSeconds(1)));
        var backwards = later.Touch(ManualTimeProvider.Start.AddDays(-1));

        Assert.Same(user, fresh);
        Assert.Equal(ManualTimeProvider.Start, user.LastSeenAt);
        Assert.Equal(ManualTimeProvider.Start.Add(BaasUser.LastSeenInterval + TimeSpan.FromSeconds(1)), later.LastSeenAt);
        Assert.Same(later, backwards);
        Assert.Equal(user.CreatedAt, later.CreatedAt);
        Assert.Equal(user.UpdatedAt, later.UpdatedAt);
        Assert.Equal(user.ETag, later.ETag);
    }

    [Fact]
    public void WithMethods_KeepProfileAndMarkTheRequest()
    {
        var user = BaasUser.CreateDevice("0123456789abcdef", ManualTimeProvider.Start);
        var at = ManualTimeProvider.Start.AddMinutes(5);

        var withDevice = user.WithDeviceAccount("aaaaaaaaaaaaaaaa", at);
        var patched = withDevice.WithAttributes(new Dictionary<string, JsonElement>(), at.AddMinutes(1));
        var without = patched.WithoutDeviceAccount("aaaaaaaaaaaaaaaa", at.AddMinutes(2));

        Assert.Equal(at, withDevice.LastSeenAt);
        Assert.Equal(at.AddMinutes(1), patched.LastSeenAt);
        Assert.Equal(at.AddMinutes(2), without.LastSeenAt);
        Assert.Equal(user.Id, without.Id);
        Assert.Empty(without.DeviceAccountIds);
    }

    [Fact]
    public async Task SuccessfulLoginAndFederation_MarkLastSeen_AndProfileReadRefreshesItThrottled()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var account = await context.RegisterAsync("Owner");
        var created = await context.BaasUsers.CreateUserAsync(CancellationToken.None);
        var idToken = context.TokenIssuer.IssueIdToken(context.SubjectOf(account), "access").Token;

        var federation = await context.BaasLogins.FederateAsync(created.DeviceAccountId, created.DevicePassword, "nintendoAccount", idToken, null, CancellationToken.None);

        Assert.True(federation.IsSuccess, $"Привязка отклонена: {federation.Status}.");
        var permanentId = ConsoleAccountIds.BaasUserId(account.Id, context.Digest);
        var permanent = (await context.BaasStore.FindUserAsync(permanentId, CancellationToken.None))!;
        Assert.Equal(context.Clock.UtcNow, permanent.LastSeenAt);
        Assert.DoesNotContain(federation.User!.Keys, key => key.Contains("lastSeen", StringComparison.OrdinalIgnoreCase));

        // Вход через минуту: отметка обновляется.
        context.Clock.Advance(TimeSpan.FromMinutes(1));
        var login = await context.BaasLogins.LoginAsync(created.DeviceAccountId, created.DevicePassword, null, CancellationToken.None);

        Assert.True(login.IsSuccess, $"Вход отклонён: {login.Status}.");
        permanent = (await context.BaasStore.FindUserAsync(permanentId, CancellationToken.None))!;
        Assert.Equal(context.Clock.UtcNow, permanent.LastSeenAt);

        // Чтение профиля консолью: через 10 секунд отметка свежая и не пишется, через промежуток обновляется.
        context.Clock.Advance(TimeSpan.FromSeconds(10));
        Assert.NotNull(await context.BaasUsers.DocumentAsync(permanentId, CancellationToken.None));
        Assert.Equal(context.Clock.UtcNow.AddSeconds(-10), (await context.BaasStore.FindUserAsync(permanentId, CancellationToken.None))!.LastSeenAt);

        context.Clock.Advance(BaasUser.LastSeenInterval);
        Assert.NotNull(await context.BaasUsers.DocumentAsync(permanentId, CancellationToken.None));
        var touched = (await context.BaasStore.FindUserAsync(permanentId, CancellationToken.None))!;
        Assert.Equal(context.Clock.UtcNow, touched.LastSeenAt);
        Assert.Equal(permanent.UpdatedAt, touched.UpdatedAt);
        Assert.Equal(permanent.ETag, touched.ETag);

        // Неизвестный профиль не читается.
        Assert.Null(await context.BaasUsers.DocumentAsync("0000000000000000", CancellationToken.None));
    }

    [Fact]
    public async Task FailedLogin_DoesNotMarkLastSeen()
    {
        using var context = ConsoleAccountsTestContext.Create();
        var created = await context.BaasUsers.CreateUserAsync(CancellationToken.None);
        var before = (await context.BaasStore.FindUserAsync(created.User.Id, CancellationToken.None))!.LastSeenAt;
        context.Clock.Advance(TimeSpan.FromHours(2));

        var wrong = await context.BaasLogins.LoginAsync(created.DeviceAccountId, "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb", null, CancellationToken.None);

        Assert.Equal(BaasLoginStatus.UnknownDeviceAccount, wrong.Status);
        Assert.Equal(before, (await context.BaasStore.FindUserAsync(created.User.Id, CancellationToken.None))!.LastSeenAt);
    }

    // Сквозной путь панели: источник BaaS, ники из Identity через адаптер панели, счётчики присутствия.
    [Fact]
    public async Task ProfileStore_OverBaasSource_ResolvesNicknamesFromIdentity()
    {
        var repository = new InMemoryAccountRepository();
        var identityAccount = IdentityAccount.Create(Owner, Nickname.Create("Owner"), ManualTimeProvider.Start);
        await repository.TryAddAsync(identityAccount, CancellationToken.None);
        var store = new InMemoryBaasAccountStore();
        await store.TryAddUserAsync(
            BaasUser.CreateLinked("0123456789abcdef", Owner, "runx:na:0000000000000001", "SW-0000-0000-0000", ManualTimeProvider.Start),
            CancellationToken.None);
        await store.TryAddUserAsync(BaasUser.CreateDevice("aaaaaaaaaaaaaaaa", ManualTimeProvider.Start.AddDays(1)), CancellationToken.None);
        var profiles = new ConsoleProfileStore(new BaasConsoleProfileSource(store), new IdentityAccountStore(repository));

        var page = await profiles.SearchAsync(new ConsoleQuery(), new PageRequest(), CancellationToken.None);

        var profile = Assert.Single(page.Items, item => item.IsLinked);
        Assert.Equal("Owner", profile.Nickname);
        Assert.Equal(RunXAccountId.ToGuid(Owner.Value), profile.AccountId);
        Assert.Equal(2, page.Info.TotalItems);
        Assert.Equal(2, await profiles.CountAsync(CancellationToken.None));
        Assert.Equal(1, await profiles.CountLinkedAsync(CancellationToken.None));
        Assert.Equal(2, await profiles.CountOnlineAsync(ManualTimeProvider.Start.AddMinutes(1), CancellationToken.None));
        // Через сутки в сети только профиль, созданный накануне: его первое обращение и есть создание.
        Assert.Equal(1, await profiles.CountOnlineAsync(ManualTimeProvider.Start.AddDays(1), CancellationToken.None));
    }
}
