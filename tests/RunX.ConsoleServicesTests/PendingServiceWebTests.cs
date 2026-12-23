using System.Net;
using Microsoft.Extensions.Logging;
using RunX.ConsoleServices.Adapters;
using RunX.ConsoleServicesTests.Support;

namespace RunX.ConsoleServicesTests;

/// <summary>
/// Службы с невыясненным форматом (виртуальные игровые карты, новости, канал уведомлений
/// магазина, параметр QR-кода профиля) отвечают пустым 404, но их запросы попадают в журнал
/// отладки описанием структуры без значений. Проверка членства включена по умолчанию и
/// отвечает о действующей подписке на обоих путях и только для своего имени сервера;
/// с выключенной настройкой её пути получает заглушка.
/// </summary>
public sealed class PendingServiceWebTests
{
    [Theory]
    [InlineData(ConsoleServicesTestApp.VermillionHost, "/v1/devices/initialize")]
    [InlineData(ConsoleServicesTestApp.NewsHost, "/api/nx/v1/topics/catalog")]
    [InlineData(ConsoleServicesTestApp.SavannaHost, "/v1/anything")]
    [InlineData(ConsoleServicesTestApp.AccountsHost, "/api/1.0.0/users/0123456789abcdef/qrcode_param")]
    public async Task UnknownServices_ReturnEmpty404AndLogShapeWithoutValues(string host, string path)
    {
        var logs = new CapturingLoggerProvider();
        await using var app = await ConsoleServicesTestApp.StartAsync(new ConsoleServicesTestSettings { Logs = logs });
        using var client = app.CreateClient();
        var request = ConsoleTestRequests.Json(HttpMethod.Post, path, "{\"device\":{\"id\":\"SECRET-VALUE-9c1d\"}}", host);
        request.WithHeader("Authorization", "Bearer SECRET-TOKEN-VALUE");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(await ConsoleTestRequests.BodyAsync(response));
        await app.StopAsync();
        var line = Assert.Single(logs.Records.Where(record => record.Category == ConsoleEndpointFilter.Category).Select(record => record.Message));
        Assert.StartsWith("HTTP POST " + host + " ", line, StringComparison.Ordinal);
        Assert.EndsWith(": 404; токен доступа в заголовке; параметров нет; JSON {device: {id: строка(17)}}", line, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET", line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PendingPaths_IdentifiersAreMasked()
    {
        var logs = new CapturingLoggerProvider();
        await using var app = await ConsoleServicesTestApp.StartAsync(new ConsoleServicesTestSettings { Logs = logs, MembershipActive = false });
        using var client = app.CreateClient();

        using var response = await client.SendAsync(
            ConsoleTestRequests.Empty(HttpMethod.Get, "/v1/users/5ec12e7a9d0c3b4f/memberships", ConsoleServicesTestApp.MembershipHost));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await app.StopAsync();
        var line = Assert.Single(logs.Records.Where(record => record.Category == ConsoleEndpointFilter.Category).Select(record => record.Message));
        Assert.StartsWith("HTTP GET " + ConsoleServicesTestApp.MembershipHost + " /v1/users/#/memberships: 404;", line, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/v1/users/0123456789abcdef/membership")]
    [InlineData("/v1/users/0123456789abcdef/memberships")]
    public async Task Membership_ByDefault_AnswersForBothPaths(string path)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, path, ConsoleServicesTestApp.MembershipHost));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await ConsoleTestRequests.ReadJsonAsync(response);
        Assert.True(json.GetProperty("active").GetBoolean());
        Assert.True(json.GetProperty("membership").GetProperty("active").GetBoolean());
        Assert.True(json.GetProperty("items")[0].GetProperty("active").GetBoolean());
    }

    [Fact]
    public async Task Membership_WhenDisabled_Returns404()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync(new ConsoleServicesTestSettings { MembershipActive = false });
        using var client = app.CreateClient();

        using var response = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, "/v1/users/0123456789abcdef/memberships", ConsoleServicesTestApp.MembershipHost));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Membership_ForOtherHosts_Returns404()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var other = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, "/v1/users/0123456789abcdef/memberships", ConsoleServicesTestApp.NewsHost));
        using var unnamed = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, "/v1/users/0123456789abcdef/memberships"));

        Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unnamed.StatusCode);
    }
}
