using System.Globalization;
using System.Net;
using RunX.SystemServices.ConnectionTest;
using RunX.SystemServicesTests.Support;

namespace RunX.SystemServicesTests;

/// <summary>
/// Маршруты проверки соединения: код ответа, тип содержимого, тело из строк и те же значения
/// в заголовках. Адрес клиента берётся из пересланного заголовка, только когда хост ему доверяет.
/// </summary>
public sealed class ConnectionTestEndpointTests
{
    [Fact]
    public async Task Time_ReturnsServerTimeAndClientAddress()
    {
        await using var app = await ConnectionTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.GetAsync(ConnectionTestEndpoints.TimePath);
        var body = await response.Content.ReadAsStringAsync();

        var expectedTime = ConnectionTestApp.NowMilliseconds.ToString(CultureInfo.InvariantCulture);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.StartsWith("text/plain", response.Content.Headers.ContentType?.ToString(), StringComparison.Ordinal);
        Assert.Equal(expectedTime + "\n127.0.0.1\n", body);
        Assert.Equal(expectedTime, Assert.Single(response.Headers.GetValues(ConnectionTestFormat.UnixTimeHeader)));
        Assert.Equal("127.0.0.1", Assert.Single(response.Headers.GetValues(ConnectionTestFormat.GlobalIpHeader)));
        Assert.Equal("no-store", Assert.Single(response.Headers.GetValues("Cache-Control")));
    }

    [Fact]
    public async Task Ip_ReturnsClientAddress()
    {
        await using var app = await ConnectionTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.GetAsync(ConnectionTestEndpoints.IpPath);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.StartsWith("text/plain", response.Content.Headers.ContentType?.ToString(), StringComparison.Ordinal);
        Assert.Equal("127.0.0.1\n", body);
        Assert.Equal("127.0.0.1", Assert.Single(response.Headers.GetValues(ConnectionTestFormat.GlobalIpHeader)));
        Assert.False(response.Headers.Contains(ConnectionTestFormat.UnixTimeHeader));
    }

    [Fact]
    public async Task ForwardedFor_IsIgnoredWhenHostDoesNotTrustProxy()
    {
        await using var app = await ConnectionTestApp.StartAsync();
        using var client = app.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, ConnectionTestEndpoints.IpPath);
        request.Headers.TryAddWithoutValidation("X-Forwarded-For", "93.184.216.34");

        using var response = await client.SendAsync(request);

        Assert.Equal("127.0.0.1\n", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ForwardedFor_IsReportedWhenHostTrustsProxy()
    {
        await using var app = await ConnectionTestApp.StartAsync(trustForwardedHeaders: true);
        using var client = app.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, ConnectionTestEndpoints.TimePath);
        request.Headers.TryAddWithoutValidation("X-Forwarded-For", "93.184.216.34");

        using var response = await client.SendAsync(request);

        var expectedTime = ConnectionTestApp.NowMilliseconds.ToString(CultureInfo.InvariantCulture);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(expectedTime + "\n93.184.216.34\n", await response.Content.ReadAsStringAsync());
        Assert.Equal("93.184.216.34", Assert.Single(response.Headers.GetValues(ConnectionTestFormat.GlobalIpHeader)));
    }

    [Fact]
    public async Task UnknownPath_Returns404()
    {
        await using var app = await ConnectionTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.GetAsync("/v1/unknown");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Post_Returns405()
    {
        await using var app = await ConnectionTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.PostAsync(ConnectionTestEndpoints.TimePath, new StringContent(string.Empty));

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }
}
