using System.Net;
using System.Text;
using System.Text.Json;
using RunX.ConsoleServicesTests.Support;

namespace RunX.ConsoleServicesTests;

/// <summary>
/// Vermillion до выхода игры в тенант: инициализация устройства и запись идентификатора канала отвечают
/// без содержимого, идентификатор устройства выводится из агента запроса (16 байт в base64 без косой черты,
/// одному устройству один идентификатор), настройка аккаунта разрешает онлайн, прочий раздел аккаунта
/// отвечает той же оболочкой. Для чужого имени сервера этих маршрутов нет.
/// </summary>
public sealed class VermillionWebTests
{
    private const string Host = ConsoleServicesTestApp.VermillionHost;
    private const string Agent = "NintendoSDK Firmware/22.5.0-1.0 (platform:NX; did:0123456789abcdef0123456789abcdef; eid:lp1)";

    [Theory]
    [InlineData("POST", "/v1/devices/initialize")]
    [InlineData("PUT", "/v1/devices/penne-id")]
    public async Task DeviceRegistration_Returns204WithoutBody(string method, string path)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        using var request = ConsoleTestRequests.Json(new HttpMethod(method), path, "{\"penneId\":\"0123456789abcdef\"}", Host);
        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await ConsoleTestRequests.BodyAsync(response));
    }

    [Fact]
    public async Task DeviceId_Is16BytesInBase64WithoutSlashAndStablePerDevice()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        var first = await DeviceIdAsync(client, Agent);
        var again = await DeviceIdAsync(client, Agent);
        var other = await DeviceIdAsync(client, Agent.Replace("0123456789abcdef", "fedcba9876543210", StringComparison.Ordinal));

        Assert.Equal(16, Convert.FromBase64String(first).Length);
        Assert.DoesNotContain("/", first, StringComparison.Ordinal);
        Assert.Equal(first, again);
        Assert.NotEqual(first, other);
    }

    [Fact]
    public async Task DeviceId_WithoutDeviceInAgent_IsStillValid()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        var value = await DeviceIdAsync(client, "NintendoSDK Firmware/22.5.0-1.0 (platform:NX; eid:lp1)");

        Assert.Equal(16, Convert.FromBase64String(value).Length);
        Assert.DoesNotContain("/", value, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AccountConfig_GrantsOnlineLicenseInPayload()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        using var response = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, "/v1/accounts/config", Host));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var inner = Encoding.UTF8.GetString(Convert.FromBase64String(document.RootElement.GetProperty("payload").GetString()!));
        Assert.True(JsonDocument.Parse(inner).RootElement.GetProperty("online_license").GetProperty("is_available").GetBoolean());
    }

    [Theory]
    [InlineData("/v1/accounts/vphyms")]
    [InlineData("/v1/accounts/anything")]
    public async Task AccountSection_ReturnsEnvelopeWithEmptyObject(string path)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        using var response = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, path, Host));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("{}", Encoding.UTF8.GetString(Convert.FromBase64String(document.RootElement.GetProperty("payload").GetString()!)));
    }

    [Fact]
    public async Task UnknownGet_Returns404_UnknownPostReturns204()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        using var get = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, "/v1/unknown", Host));
        using var post = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Post, "/v1/unknown", Host));

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, post.StatusCode);
    }

    [Fact]
    public async Task OtherHosts_DoNotGetVermillionAnswers()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();
        using var response = await client.SendAsync(
            ConsoleTestRequests.Empty(HttpMethod.Get, "/v1/devices/vermillion-device-id", ConsoleServicesTestApp.SavannaHost).WithHeader("User-Agent", Agent));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static async Task<string> DeviceIdAsync(HttpClient client, string agent)
    {
        using var response = await client.SendAsync(
            ConsoleTestRequests.Empty(HttpMethod.Get, "/v1/devices/vermillion-device-id", Host).WithHeader("User-Agent", agent));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("vermillionDeviceId").GetString()!;
    }
}
