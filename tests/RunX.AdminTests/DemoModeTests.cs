using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using RunX.Admin.Domain;
using RunX.Admin.Ports;
using RunX.AdminTests.Support;

namespace RunX.AdminTests;

/// <summary>
/// Проверки демо-режима: вымышленные данные загружаются только при Admin:DemoMode=true,
/// по умолчанию хранилища пусты. Демо-режим не меняет правила входа.
/// </summary>
public sealed class DemoModeTests
{
    [Fact]
    public async Task DemoMode_LoadsSeededDataAndShowsBanner()
    {
        await using var app = await AdminTestApp.StartAsync(demoMode: true);
        using var client = app.CreateClient();
        await AdminTestApp.LoginAsync(client);

        var status = JsonSerializer.Deserialize<JsonElement>(await client.GetStringAsync("/admin/api/status"));
        Assert.Equal(40, status.GetProperty("counters").GetProperty("accounts").GetInt32());
        Assert.True(status.GetProperty("counters").GetProperty("devices").GetInt32() > 0);
        Assert.True(status.GetProperty("counters").GetProperty("activeSessions").GetInt32() > 0);
        Assert.True(status.GetProperty("counters").GetProperty("activeTickets").GetInt32() > 0);
        Assert.True(status.GetProperty("counters").GetProperty("openRooms").GetInt32() > 0);

        var html = await client.GetStringAsync("/admin");
        Assert.Contains("Демо-режим", html, StringComparison.Ordinal);
        var audit = await app.Services.GetRequiredService<IAuditLog>().QueryAsync(new AuditFilter(), new PageRequest(), CancellationToken.None);
        Assert.True(audit.Info.TotalItems >= 12);
    }

    [Fact]
    public async Task DemoModeOff_LeavesStoresEmpty()
    {
        await using var app = await AdminTestApp.StartAsync(demoMode: false);
        using var client = app.CreateClient();
        await AdminTestApp.LoginAsync(client);

        var status = JsonSerializer.Deserialize<JsonElement>(await client.GetStringAsync("/admin/api/status"));
        Assert.Equal(0, status.GetProperty("counters").GetProperty("accounts").GetInt32());
        Assert.Equal(0, status.GetProperty("counters").GetProperty("openRooms").GetInt32());
        Assert.True(status.GetProperty("isHealthy").GetBoolean());

        var html = await client.GetStringAsync("/admin");
        Assert.DoesNotContain("Демо-режим", html, StringComparison.Ordinal);
        Assert.Contains("Аккаунты не найдены.", await client.GetStringAsync("/admin/accounts"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task WithoutConfiguredAdministrator_NobodyCanLogIn()
    {
        await using var app = await AdminTestApp.StartAsync(withAdministrator: false);
        using var client = app.CreateClient();

        var response = await AdminTestApp.LoginAsync(client);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Неверное имя или пароль.", await AdminTestApp.BodyAsync(response), StringComparison.Ordinal);
    }

    [Fact]
    public async Task MalformedPasswordHash_FailsAtStartup()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => AdminTestApp.StartAsync(configure: settings =>
            settings["Admin:Administrators:0:PasswordHash"] = "not-a-hash"));
    }
}
