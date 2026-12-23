using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RunX.ConsoleServices;
using RunX.ConsoleServices.Adapters;
using RunX.ConsoleServicesTests.Support;

namespace RunX.ConsoleServicesTests;

/// <summary>
/// Правила запуска модуля: вне Development без пути к ключу хост не запускается, в Development
/// без пути используется временный ключ с предупреждением, с путём ключ создаётся и сохраняется
/// между перезапусками. В журнал попадают только факт запуска и создания ключа, метод, путь
/// и код ответа: тела и заголовки запросов консоли в журнал не пишутся.
/// </summary>
public sealed class ConsoleServicesModuleTests
{
    [Fact]
    public void AddConsoleServices_ProductionWithoutKeyPath_Throws()
    {
        var builder = ConsoleServicesTestApp.CreateBuilder(
            new ConsoleServicesTestSettings { EnvironmentName = Environments.Production, WithoutKeyPath = true });

        var error = Assert.Throws<InvalidOperationException>(() => builder.Services.AddConsoleServices(builder.Configuration));

        Assert.Contains("ConsoleServices:KeyPath", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AddConsoleServices_StagingWithoutKeyPath_Throws()
    {
        var builder = ConsoleServicesTestApp.CreateBuilder(
            new ConsoleServicesTestSettings { EnvironmentName = Environments.Staging, WithoutKeyPath = true });

        Assert.Throws<InvalidOperationException>(() => builder.Services.AddConsoleServices(builder.Configuration));
    }

    [Fact]
    public async Task AddConsoleServices_DevelopmentWithoutKeyPath_UsesTemporaryKeyAndWarns()
    {
        var logs = new CapturingLoggerProvider();
        await using var app = await ConsoleServicesTestApp.StartAsync(
            new ConsoleServicesTestSettings { EnvironmentName = Environments.Development, WithoutKeyPath = true, Logs = logs });
        using var client = app.CreateClient();

        using var response = await client.SendAsync(ConsoleTestRequests.Empty(HttpMethod.Get, "/keys", ConsoleServicesTestApp.DcertHost));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("keys", await ConsoleTestRequests.BodyAsync(response), StringComparison.Ordinal);
        var warning = Assert.Single(logs.Records, record => record.Level == LogLevel.Warning);
        Assert.Contains("временный", warning.Message, StringComparison.Ordinal);
        Assert.Contains("ConsoleServices:KeyPath", warning.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AddConsoleServices_WithKeyPath_CreatesKeyAndLogsFact()
    {
        var logs = new CapturingLoggerProvider();
        await using var app = await ConsoleServicesTestApp.StartAsync(new ConsoleServicesTestSettings { Logs = logs });

        Assert.True(Path.IsPathRooted(app.Options.KeyPath));
        Assert.True(File.Exists(app.Options.KeyPath));
        Assert.StartsWith("-----BEGIN PRIVATE KEY-----", File.ReadAllText(app.Options.KeyPath), StringComparison.Ordinal);

        var notices = logs.Records.Where(record => record.Category == typeof(ConsoleServicesStartupNotice).FullName).ToList();
        Assert.Equal(3, notices.Count);
        Assert.Contains("Службы консоли запущены", notices[0].Message, StringComparison.Ordinal);
        Assert.Contains("Создан новый ключ", notices[1].Message, StringComparison.Ordinal);
        Assert.Contains("в памяти процесса", notices[2].Message, StringComparison.Ordinal);
        Assert.DoesNotContain(app.Options.KeyPath, notices[1].Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Restart_KeepsKeyIdentifier()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.File("nested", "rsa.pem");
        string firstKid;

        await using (var first = await ConsoleServicesTestApp.StartAsync(new ConsoleServicesTestSettings { KeyPath = path }))
        {
            firstKid = await ReadKidAsync(first);
        }

        var logs = new CapturingLoggerProvider();
        await using (var second = await ConsoleServicesTestApp.StartAsync(new ConsoleServicesTestSettings { KeyPath = path, Logs = logs }))
        {
            Assert.Equal(firstKid, await ReadKidAsync(second));
        }

        // Существующий ключ не пересоздаётся, поэтому записи о создании ключа нет.
        Assert.DoesNotContain(logs.Records, record => record.Message.Contains("Создан новый ключ", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AddConsoleServices_BrokenKeyFile_Throws()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.File("rsa.pem");
        File.WriteAllText(path, "broken");
        var builder = ConsoleServicesTestApp.CreateBuilder(new ConsoleServicesTestSettings { KeyPath = path });

        Assert.Throws<InvalidOperationException>(() => builder.Services.AddConsoleServices(builder.Configuration));
    }

    [Fact]
    public void AddConsoleServices_ResolvesKeyPathFromContentRoot()
    {
        var contentRoot = Path.Combine(Path.GetTempPath(), "runx-consoleservices-root-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(contentRoot);
        try
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production, ContentRootPath = contentRoot });
            var configuration = (ConfigurationManager)builder.Configuration;
            configuration.Sources.Clear();
            configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["ConsoleServices:KeyPath"] = "keys/rsa.pem" });

            var options = builder.Services.AddConsoleServices(builder.Configuration);

            Assert.Equal(Path.GetFullPath(Path.Combine(contentRoot, "keys", "rsa.pem")), options.KeyPath);
            Assert.True(File.Exists(options.KeyPath));
        }
        finally
        {
            Directory.Delete(contentRoot, recursive: true);
        }
    }

    [Fact]
    public void AddConsoleServices_WithoutEnvironment_Throws()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection().Build();

        Assert.Throws<InvalidOperationException>(() => services.AddConsoleServices(configuration));

        var environment = new TestHostEnvironment(Environments.Development);
        var options = services.AddConsoleServices(configuration, environment);
        Assert.Null(options.KeyPath);
    }

    [Fact]
    public async Task Requests_AreLoggedAtDebugWithMethodHostPathStatusAndShapeOnly()
    {
        var logs = new CapturingLoggerProvider();
        await using var app = await ConsoleServicesTestApp.StartAsync(new ConsoleServicesTestSettings { Logs = logs });
        using var client = app.CreateClient();
        const string marker = "SECRET-MARKER-7f3a9c";
        // Идентификатор в пути (шестнадцатеричные цифры, как у настоящих идентификаторов консоли).
        const string pathMarker = "5ec12e7a9d0c3b4f";

        await SendMarkedRequestsAsync(client, marker, pathMarker);
        await app.StopAsync();

        // Журнал запросов: уровень Debug, метод, имя сервера, путь с именами параметров и код ответа.
        var requests = logs.Records
            .Where(record => record.Category == ConsoleEndpointFilter.Category)
            .Select(record => (record.Level, record.Message))
            .ToList();
        Assert.All(requests, record => Assert.Equal(LogLevel.Debug, record.Level));
        Assert.Equal(
            [
                "HTTP POST " + ConsoleServicesTestApp.DauthHost + " /v8/challenge: 200;",
                "HTTP POST " + ConsoleServicesTestApp.DauthHost + " /v8/device_auth_tokens: 400;",
                "HTTP POST " + ConsoleServicesTestApp.DauthHost + " /v8/device_auth_tokens: 400;",
                "HTTP POST " + ConsoleServicesTestApp.DauthHost + " /v8/device_auth_tokens: 400;",
                "HTTP POST " + ConsoleServicesTestApp.AauthHost + " /v5/application_auth_token: 200;",
                "HTTP POST " + ConsoleServicesTestApp.AauthHost + " /v5/application_auth_token: 400;",
                "HTTP POST " + ConsoleServicesTestApp.DragonsHost + " /v2/elicenses/exercise: 200;",
                "HTTP POST " + ConsoleServicesTestApp.DragonsHost + " /v2/elicenses/unknown_route: 200;",
                "HTTP GET " + ConsoleServicesTestApp.AauthHost + " /v1/time: 200;",
                "HTTP POST " + ConsoleServicesTestApp.BaasHost + " /1.0.0/application/token: 200;",
                "HTTP POST " + ConsoleServicesTestApp.BaasHost + " /1.0.0/devices/snapshot: 200;",
                "HTTP POST " + ConsoleServicesTestApp.BaasHost + " /1.0.0/login: 400;",
                "HTTP POST " + ConsoleServicesTestApp.BaasHost + " /1.0.0/federation: 400;",
                "HTTP PATCH " + ConsoleServicesTestApp.BaasHost + " /1.0.0/users/{id}: 404;",
                "HTTP GET " + ConsoleServicesTestApp.BaasHost + " /2.0.0/users/{id}/friends: 200;",
                "HTTP PUT " + ConsoleServicesTestApp.BaasHost + " /1.0.0/push_channels/{user}/{device}: 200;",
                "HTTP GET " + ConsoleServicesTestApp.CdnImageHost + " /1/{image}: 200;",
                "HTTP POST " + ConsoleServicesTestApp.AccountsHost + " /connect/1.0.0/authorize: 400;",
                "HTTP POST " + ConsoleServicesTestApp.AccountsHost + " /connect/1.0.0/api/token: 400;",
                "HTTP GET " + ConsoleServicesTestApp.ApiAccountsHost + " /2.0.0/users/me: 401;",
            ],
            requests.Select(record => record.Message[..(record.Message.IndexOf("; ", StringComparison.Ordinal) + 1)]));

        // После кода ответа идёт структура запроса: имена полей и их типы.
        Assert.EndsWith("; JSON {key_generation: число, mac: строка(20)}", requests[0].Message, StringComparison.Ordinal);
        Assert.Contains(requests, record => record.Message.EndsWith(
            "; форма: application_id, application_version, cert, device_auth_token", StringComparison.Ordinal));
        Assert.Contains(requests, record => record.Message.EndsWith("; параметров нет; тела нет", StringComparison.Ordinal));

        // Ни одна категория хоста не получает тела и заголовки запросов: ни в сообщениях, ни в исключениях.
        Assert.DoesNotContain(logs.Records, record => record.Message.Contains(marker, StringComparison.Ordinal));
        Assert.DoesNotContain(logs.Records, record => record.Message.Contains("Bearer", StringComparison.Ordinal));
        Assert.Contains(logs.Records, record => record.Message.Contains("Request finished", StringComparison.Ordinal));

        // Журнал служб консоли не получает и значений параметров пути.
        Assert.DoesNotContain(requests, record => record.Message.Contains(pathMarker, StringComparison.Ordinal));
    }

    // Запросы с маркером в теле и в заголовке по всем службам, включая отказы разбора.
    private static async Task SendMarkedRequestsAsync(HttpClient client, string marker, string pathMarker)
    {
        var requests = new List<HttpRequestMessage>
        {
            ConsoleTestRequests.Json(HttpMethod.Post, "/v8/challenge", "{\"key_generation\":21,\"mac\":\"" + marker + "\"}", ConsoleServicesTestApp.DauthHost),
            ConsoleTestRequests.Json(HttpMethod.Post, "/v8/device_auth_tokens", "{\"challenge\":\"" + marker + "\",\"token_requests\":[{\"client_id\":\"" + marker + "\"}]}", ConsoleServicesTestApp.DauthHost),
            ConsoleTestRequests.Json(HttpMethod.Post, "/v8/device_auth_tokens", "{\"device_auth_token\":\"" + marker + "\"}", ConsoleServicesTestApp.DauthHost),
            ConsoleTestRequests.Json(HttpMethod.Post, "/v8/device_auth_tokens", "{\"broken\":\"" + marker + "\"", ConsoleServicesTestApp.DauthHost),
            ConsoleTestRequests.Form(HttpMethod.Post, "/v5/application_auth_token", ConsoleServicesTestApp.AauthHost,
                ("application_id", ConsoleTestFlow.ApplicationId), ("application_version", ConsoleTestFlow.ApplicationVersion), ("device_auth_token", marker), ("cert", marker)),
            ConsoleTestRequests.Form(HttpMethod.Post, "/v5/application_auth_token", ConsoleServicesTestApp.AauthHost, ("device_auth_token", marker)),
            ConsoleTestRequests.Json(HttpMethod.Post, "/v2/elicenses/exercise", "{\"elicense_ids\":[\"" + marker + "\"]}", ConsoleServicesTestApp.DragonsHost),
            ConsoleTestRequests.Json(HttpMethod.Post, "/v2/elicenses/unknown_route", "{\"na_id\":\"" + marker + "\"}", ConsoleServicesTestApp.DragonsHost),
            ConsoleTestRequests.Empty(HttpMethod.Get, "/v1/time", ConsoleServicesTestApp.AauthHost),
            ConsoleTestRequests.Form(HttpMethod.Post, "/1.0.0/application/token", ConsoleServicesTestApp.BaasHost, ("grantType", "public_client"), ("assertion", marker)),
            ConsoleTestRequests.Json(HttpMethod.Post, "/1.0.0/devices/snapshot", "{\"userIds\":[\"" + marker + "\"]}", ConsoleServicesTestApp.BaasHost),
            ConsoleTestRequests.Form(HttpMethod.Post, "/1.0.0/login", ConsoleServicesTestApp.BaasHost, ("id", marker), ("password", marker)),
            ConsoleTestRequests.Form(HttpMethod.Post, "/1.0.0/federation", ConsoleServicesTestApp.BaasHost, ("id", marker), ("password", marker), ("idp", "nintendoAccount"), ("idToken", marker)),
            ConsoleTestRequests.Json(HttpMethod.Patch, "/1.0.0/users/" + pathMarker, "{\"nickname\":\"" + marker + "\"}", ConsoleServicesTestApp.BaasHost),
            ConsoleTestRequests.Empty(HttpMethod.Get, "/2.0.0/users/" + pathMarker + "/friends", ConsoleServicesTestApp.BaasHost),
            ConsoleTestRequests.Json(HttpMethod.Put, "/1.0.0/push_channels/" + pathMarker + "/" + pathMarker, "{\"service\":\"" + marker + "\",\"deviceToken\":\"" + marker + "\"}", ConsoleServicesTestApp.BaasHost),
            ConsoleTestRequests.Empty(HttpMethod.Get, "/1/" + pathMarker, ConsoleServicesTestApp.CdnImageHost),
            ConsoleTestRequests.Form(HttpMethod.Post, "/connect/1.0.0/authorize", ConsoleServicesTestApp.AccountsHost,
                ("nickname", marker), ("password", marker), ("client_id", "c"), ("redirect_uri", "nintendo://account.nx.sys"), ("response_type", "code")),
            ConsoleTestRequests.Form(HttpMethod.Post, "/connect/1.0.0/api/token", ConsoleServicesTestApp.AccountsHost, ("grant_type", "refresh_token"), ("refresh_token", marker)),
            ConsoleTestRequests.Empty(HttpMethod.Get, "/2.0.0/users/me", ConsoleServicesTestApp.ApiAccountsHost),
        };

        foreach (var request in requests)
        {
            using (request.WithHeader("X-Nintendo-PowerState", marker).WithHeader("DeviceAuthorization", "Bearer " + marker))
            {
                using var response = await client.SendAsync(request);
                Assert.NotEqual(HttpStatusCode.InternalServerError, response.StatusCode);
            }
        }
    }

    private static async Task<string> ReadKidAsync(ConsoleServicesTestApp app)
    {
        using var client = app.CreateClient();
        var jwks = await ConsoleTestFlow.GetKeysAsync(client);
        return Assert.Single(jwks.GetProperty("keys").EnumerateArray()).GetProperty("kid").GetString()!;
    }
}
