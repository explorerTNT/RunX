using System.Net;
using Microsoft.Extensions.DependencyInjection;
using RunX.Admin.Domain;
using RunX.Admin.Ports;
using RunX.AdminTests.Support;

namespace RunX.AdminTests;

/// <summary>
/// Проверки защиты от CSRF: действие без маркера antiforgery отклоняется с 400 и ничего
/// не меняет, через GET состояние не меняется, с маркером действие выполняется и попадает в аудит.
/// </summary>
public sealed class AdminAntiforgeryTests
{
    [Fact]
    public async Task PostWithoutToken_IsRejectedAndChangesNothing()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();
        await AdminTestApp.LoginAsync(client);
        var account = await FirstAccountAsync(app);

        var response = await AdminTestApp.PostAsync(client, $"/Admin/Accounts/Details/{account.Id}?handler=Block", "/admin/accounts", includeToken: false);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False((await app.Services.GetRequiredService<IAccountQueries>().GetAsync(account.Id, CancellationToken.None))!.IsBlocked);
        var audit = await app.Services.GetRequiredService<IAuditLog>().QueryAsync(new AuditFilter(AdminName: AdminTestApp.AdminName), new PageRequest(), CancellationToken.None);
        Assert.DoesNotContain(audit.Items, entry => entry.Action == AdminActions.BlockAccount);
    }

    [Fact]
    public async Task PostWithForgedToken_IsRejected()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();
        await AdminTestApp.LoginAsync(client);
        var account = await FirstAccountAsync(app);

        var response = await client.PostAsync($"/Admin/Accounts/Details/{account.Id}?handler=Block", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            [AdminTestApp.AntiforgeryField] = "CfDJ8-forged-token-value",
        }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False((await app.Services.GetRequiredService<IAccountQueries>().GetAsync(account.Id, CancellationToken.None))!.IsBlocked);
    }

    [Fact]
    public async Task GetWithHandlerName_DoesNotChangeState()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();
        await AdminTestApp.LoginAsync(client);
        var account = await FirstAccountAsync(app);

        // GET с именем обработчика просто показывает карточку: действие выполняет только POST.
        var response = await client.GetAsync($"/Admin/Accounts/Details/{account.Id}?handler=Block");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False((await app.Services.GetRequiredService<IAccountQueries>().GetAsync(account.Id, CancellationToken.None))!.IsBlocked);
    }

    [Fact]
    public async Task PostWithToken_PerformsActionAndAudits()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();
        await AdminTestApp.LoginAsync(client);
        var account = await FirstAccountAsync(app);
        var details = $"/Admin/Accounts/Details/{account.Id}";

        var response = await AdminTestApp.PostAsync(client, details + "?handler=Block", details);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.True((await app.Services.GetRequiredService<IAccountQueries>().GetAsync(account.Id, CancellationToken.None))!.IsBlocked);
        var audit = await app.Services.GetRequiredService<IAuditLog>().QueryAsync(new AuditFilter(AdminName: AdminTestApp.AdminName, Action: AdminActions.BlockAccount), new PageRequest(), CancellationToken.None);
        Assert.Single(audit.Items);
    }

    [Fact]
    public async Task LoginPostWithoutToken_IsRejected()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();
        await client.GetStringAsync("/admin/login");

        var response = await client.PostAsync("/admin/login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["name"] = AdminTestApp.AdminName,
            ["password"] = AdminTestApp.AdminPassword,
        }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/admin")).StatusCode);
    }

    [Fact]
    public async Task RoleChange_WithInvalidRoleValue_IsRejectedWithoutChange()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();
        await AdminTestApp.LoginAsync(client);
        var account = await FirstAccountAsync(app);
        var details = $"/Admin/Accounts/Details/{account.Id}";

        var response = await AdminTestApp.PostAsync(client, details + "?handler=Role", details, true, ("role", "Superuser"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(account.Role, (await app.Services.GetRequiredService<IAccountQueries>().GetAsync(account.Id, CancellationToken.None))!.Role);
        Assert.Contains("Такой роли не существует.", await client.GetStringAsync(details), StringComparison.Ordinal);
    }

    private static async Task<Account> FirstAccountAsync(AdminTestApp app) =>
        Assert.Single((await app.Services.GetRequiredService<IAccountQueries>().SearchAsync(new AccountQuery(IsBlocked: false), new PageRequest(1, 1), CancellationToken.None)).Items);
}
