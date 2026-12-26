using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using RunX.Admin;
using RunX.Admin.Adapters;
using RunX.Admin.Domain;
using RunX.Admin.Ports;
using RunX.Admin.Adapters.Memory;
using RunX.AdminTests.Support;
using RunX.Identity.Adapters.Memory;
using RunX.Identity.Ports;
using IdentityAccount = RunX.Identity.Domain.Account;
using AccountId = RunX.Identity.Domain.AccountId;
using Nickname = RunX.Identity.Domain.Nickname;

namespace RunX.AdminTests;

/// <summary>
/// Страница «Консоли» и обзор: в демо-режиме список заполнен вымышленными профилями и поиск
/// работает; с настоящими хранилищами (Identity и источник служб консоли) страница показывает
/// реальный аккаунт с идентификатором RunX, карточка аккаунта скрывает действия, а обзор считает
/// настоящие данные. Внешних идентификаторов профиля на страницах нет, потому что их нет в записи.
/// </summary>
public sealed class AdminConsolesPageTests
{
    private const string PagePath = "/admin/consoles";

    private static readonly DateTimeOffset Created = new(2031, 5, 7, 7, 8, 9, TimeSpan.Zero);

    [Fact]
    public async Task DemoMode_ListsSeededProfilesAndCountsThem()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();
        await AdminTestApp.LoginAsync(client);

        var html = await client.GetStringAsync(PagePath);
        var status = JsonSerializer.Deserialize<JsonElement>(await client.GetStringAsync("/admin/api/status"));

        Assert.Contains("Профили консоли", html, StringComparison.Ordinal);
        Assert.Contains("badge-ok\">Привязан<", html, StringComparison.Ordinal);
        Assert.Contains("badge-muted\">Временный<", html, StringComparison.Ordinal);
        Assert.Contains("badge-ok\">В сети<", html, StringComparison.Ordinal);
        Assert.Contains("badge-muted\">Не в сети<", html, StringComparison.Ordinal);
        Assert.Contains(">Консоли<", html, StringComparison.Ordinal);
        Assert.Contains("Привязка консоли", html, StringComparison.Ordinal);
        Assert.Equal(18, status.GetProperty("counters").GetProperty("consoles").GetInt32());
        Assert.Equal(3, status.GetProperty("counters").GetProperty("onlineConsoles").GetInt32());
    }

    [Fact]
    public async Task DemoMode_SearchAndLinkFilterNarrowTheList()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();
        await AdminTestApp.LoginAsync(client);

        var byNickname = await client.GetStringAsync(PagePath + "?q=" + Uri.EscapeDataString("Лис"));
        var unlinked = await client.GetStringAsync(PagePath + "?link=unlinked");
        var none = await client.GetStringAsync(PagePath + "?q=" + Uri.EscapeDataString("нет-такого-ника"));

        Assert.Contains("Лис", byNickname, StringComparison.Ordinal);
        Assert.DoesNotContain("Волк", byNickname, StringComparison.Ordinal);
        Assert.Contains("Записей: 3", unlinked, StringComparison.Ordinal);
        Assert.Contains("Профили консоли не найдены", none, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LiveStores_ShowRealAccountsAndConsoles()
    {
        const ulong accountIdValue = 0x0123456789abcdefUL;
        var accounts = new InMemoryAccountRepository();
        await accounts.TryAddAsync(IdentityAccount.Create(new AccountId(accountIdValue), Nickname.Create("Owner"), Created.AddDays(-1)), CancellationToken.None);
        var consoles = new InMemoryConsoleProfileSource();
        consoles.Add(new ConsoleProfileEntry(RunXAccountId.ToGuid(accountIdValue), Created, DateTimeOffset.UtcNow));

        await using var app = await AdminTestApp.StartAsync(demoMode: false, configureServices: services =>
        {
            services.AddSingleton<IAccountRepository>(accounts);
            services.AddSingleton<IConsoleProfileSource>(consoles);
            services.AddAdminLiveStores();
        });
        using var client = app.CreateClient();
        await AdminTestApp.LoginAsync(client);

        var list = await client.GetStringAsync(PagePath);
        var accountsPage = await client.GetStringAsync("/admin/accounts");
        var details = await client.GetStringAsync("/admin/accounts/details/" + RunXAccountId.ToGuid(accountIdValue).ToString("D"));
        var status = JsonSerializer.Deserialize<JsonElement>(await client.GetStringAsync("/admin/api/status"));

        Assert.Contains("Owner", list, StringComparison.Ordinal);
        Assert.Contains(accountIdValue.ToString("x16"), list, StringComparison.Ordinal);
        Assert.Contains("badge-ok\">В сети<", list, StringComparison.Ordinal);
        Assert.Contains("Owner", accountsPage, StringComparison.Ordinal);
        Assert.Contains(accountIdValue.ToString("x16"), accountsPage, StringComparison.Ordinal);
        Assert.Contains("Идентификатор RunX", details, StringComparison.Ordinal);
        Assert.Contains(IAccountEditing.ReadOnlyMessage, details, StringComparison.Ordinal);
        Assert.DoesNotContain("Заблокировать аккаунт", details, StringComparison.Ordinal);
        Assert.Equal(1, status.GetProperty("counters").GetProperty("accounts").GetInt32());
        Assert.Equal(1, status.GetProperty("counters").GetProperty("consoles").GetInt32());
        Assert.Equal(1, status.GetProperty("counters").GetProperty("onlineConsoles").GetInt32());
        Assert.Equal(LiveServerStatus.StorageDescription, status.GetProperty("storage").GetString());
    }

    [Fact]
    public async Task LiveStores_UnlinkedProfileShowsNoAccountAndNoLastSeen()
    {
        var consoles = new InMemoryConsoleProfileSource();
        consoles.Add(new ConsoleProfileEntry(null, Created, null));
        await using var app = await AdminTestApp.StartAsync(demoMode: false, configureServices: services =>
        {
            services.AddSingleton<IAccountRepository>(new InMemoryAccountRepository());
            services.AddSingleton<IConsoleProfileSource>(consoles);
            services.AddAdminLiveStores();
        });
        using var client = app.CreateClient();
        await AdminTestApp.LoginAsync(client);

        var html = await client.GetStringAsync(PagePath);
        var status = JsonSerializer.Deserialize<JsonElement>(await client.GetStringAsync("/admin/api/status"));

        Assert.Contains("нет аккаунта", html, StringComparison.Ordinal);
        Assert.Contains("badge-muted\">Временный<", html, StringComparison.Ordinal);
        Assert.Contains("badge-muted\">Не в сети<", html, StringComparison.Ordinal);
        Assert.DoesNotContain("badge-ok\">В сети<", html, StringComparison.Ordinal);
        Assert.Contains("07.05.2031 07:08:09 UTC", html, StringComparison.Ordinal);
        Assert.Equal(1, status.GetProperty("counters").GetProperty("consoles").GetInt32());
        Assert.Equal(0, status.GetProperty("counters").GetProperty("onlineConsoles").GetInt32());
        Assert.Equal(0, status.GetProperty("counters").GetProperty("accounts").GetInt32());
    }

    [Fact]
    public async Task Anonymous_ConsolesPage_RedirectsToLogin()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();

        var response = await client.GetAsync(PagePath);

        Assert.Equal(System.Net.HttpStatusCode.Redirect, response.StatusCode);
    }
}
