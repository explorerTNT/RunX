using System.Buffers.Text;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RunX.ConsoleServices.Adapters;
using RunX.ConsoleServices.Domain;
using RunX.ConsoleServices.Ports;
using RunX.Identity.Domain;
using RunX.Npln;
using RunX.Npln.Domain;

namespace RunX.NplnTests;

/// <summary>
/// Настоящий сервер NPLN в памяти процесса: те же службы, перехватчик и HTTP/2, что и на сервере RunX,
/// но с временным ключом и хранилищем профилей. Тест изображает консоль настоящим gRPC-клиентом.
/// </summary>
public sealed class NplnTestServer : IAsyncDisposable
{
    public const string TenantId = "t-dce9377b-lp1";
    public const string SplatoonTitleId = "0100c2500fc20000";
    public const string TenantResource = "tenants/" + TenantId;

    private readonly RsaTokenSigner _consoleTokenSigner;
    private readonly WebApplication _app;

    private NplnTestServer(WebApplication app, int port, InMemoryBaasAccountStore accounts, RsaTokenSigner consoleTokenSigner)
    {
        _app = app;
        Port = port;
        Accounts = accounts;
        _consoleTokenSigner = consoleTokenSigner;
    }

    public delegate void ConfigureServices(IServiceCollection services);

    public delegate void ConfigureApp(WebApplication app);

    /// <summary>Внешний идентификатор профиля консоли, привязанного к аккаунту RunX.</summary>
    public string ExternalId { get; } = "0123456789abcdef";

    public string Nickname { get; } = "Игрок";

    public int Port { get; }

    public string Address => $"http://127.0.0.1:{Port}";

    /// <summary>Хранилище профилей консоли: общее для теста и сервера.</summary>
    public InMemoryBaasAccountStore Accounts { get; }

    /// <summary>Имя игрока NPLN, которое сервер выводит из профиля теста.</summary>
    public string UserName => NplnNames.UserId(ExternalId, new SystemConsoleDigest());

    public static async Task<NplnTestServer> StartAsync(ConfigureServices? configureServices = null, ConfigureApp? configureApp = null)
    {
        var accounts = new InMemoryBaasAccountStore();
        var consoleTokenSigner = new RsaTokenSigner(RSA.Create(2048));
        var builder = WebApplication.CreateBuilder();
        builder.Logging.SetMinimumLevel(LogLevel.Warning);
        builder.WebHost.ConfigureKestrel(kestrel =>
            kestrel.Listen(IPAddress.Loopback, 0, listen => listen.Protocols = HttpProtocols.Http2));
        builder.Services.AddNpln(builder.Configuration);
        builder.Services.AddSingleton<IBaasAccountStore>(accounts);
        builder.Services.AddSingleton<ITokenSigner>(consoleTokenSigner);
        builder.Services.AddSingleton<IConsoleDigest, SystemConsoleDigest>();
        configureServices?.Invoke(builder.Services);
        var app = builder.Build();
        app.MapNpln(0);
        configureApp?.Invoke(app);
        await app.StartAsync();
        var port = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses
            .Select(address => new Uri(address).Port)
            .First();
        var running = new NplnTestServer(app, port, accounts, consoleTokenSigner);
        await running.AddLinkedProfileAsync();
        return running;
    }

    /// <summary>Профиль консоли, привязанный к аккаунту RunX: его токен игра предъявляет при входе.</summary>
    private async Task AddLinkedProfileAsync()
    {
        await Accounts.TryAddUserAsync(BaasUser.CreateLinked(
            ExternalId,
            new AccountId(0x5A5A5A5A5A5A5A5AUL),
            "runx:na:0000000000000001",
            "SW-0000-0000-0000",
            DateTimeOffset.UnixEpoch), CancellationToken.None);
        var stored = await Accounts.FindUserAsync(ExternalId, CancellationToken.None);
        var attributes = new Dictionary<string, JsonElement>
        {
            ["nickname"] = JsonSerializer.SerializeToElement(Nickname),
        };
        await Accounts.SaveUserAsync(stored!.WithAttributes(attributes, DateTimeOffset.UnixEpoch), CancellationToken.None);
    }

    /// <summary>Токен профиля консоли в том виде, в каком его выдаёт сервер аккаунтов RunX.</summary>
    public string IssueConsoleIdToken(string? externalId = null, string applicationId = SplatoonTitleId, DateTimeOffset? expiresAt = null)
    {
        var now = TimeProvider.System.GetUtcNow();
        var header = JsonSerializer.Serialize(new { alg = "RS256", typ = "JWT", kid = _consoleTokenSigner.Kid });
        var payload = JsonSerializer.Serialize(new
        {
            aud = "e0d67c509fb203858ebcb2fe3f88c2aa",
            sub = externalId ?? ExternalId,
            nintendo = new { at = now.ToUnixTimeSeconds(), av = "002a0000", hm = false, ph = "PROD", ai = applicationId, edi = "lp1", opp = "MEMBERSHIP_REQUIRED" },
            iss = "https://e0d67c509fb203858ebcb2fe3f88c2aa.baas.nintendo.com",
            typ = "id_token",
            exp = (expiresAt ?? now.AddHours(3)).ToUnixTimeSeconds(),
            iat = now.ToUnixTimeSeconds(),
            jti = Guid.NewGuid().ToString(),
        });
        var signingInput = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(header)) + "." + Base64Url.EncodeToString(Encoding.UTF8.GetBytes(payload));
        return signingInput + "." + Base64Url.EncodeToString(_consoleTokenSigner.Sign(Encoding.ASCII.GetBytes(signingInput)));
    }

    /// <summary>Соединение, как у игры: HTTP/2 без шифрования, к тестовому серверу.</summary>
    public GrpcChannel CreateChannel() => GrpcChannel.ForAddress(Address);

    /// <summary>Метаданные вызова: тенант игра указывает всегда.</summary>
    public static Metadata TenantMetadata() => new() { { "npln-tenant-id", TenantId } };

    /// <summary>Метаданные вызова с токеном доступа и именем игрока.</summary>
    public static Metadata CallerMetadata(string accessToken, string userName)
    {
        var metadata = TenantMetadata();
        metadata.Add("authorization", "bearer " + accessToken);
        metadata.Add("uid", userName);
        return metadata;
    }

    /// <summary>Разбирает подробность ошибки из ответа: игра читает код именно оттуда.</summary>
    public static Nn.Npln.Errdetails.NError? ErrorDetail(RpcException exception)
    {
        var raw = exception.Trailers.GetValueBytes("grpc-status-details-bin");
        if (raw is null || raw.Length == 0)
        {
            return null;
        }

        var status = Google.Rpc.Status.Parser.ParseFrom(raw);
        return status.Details.Count == 0 || !status.Details[0].Is(Nn.Npln.Errdetails.NError.Descriptor)
            ? null
            : status.Details[0].Unpack<Nn.Npln.Errdetails.NError>();
    }

    /// <summary>Вход в тенант токеном профиля теста: выдаёт готовый токен доступа.</summary>
    public async Task<(string AccessToken, string UserName)> SignInAsync()
    {
        using var channel = CreateChannel();
        var response = await new Nn.Npln.Auth.V1.Auth.AuthClient(channel).IssuePrearrangedUserTokenAsync(
            new Nn.Npln.Auth.V1.IssuePrearrangedUserTokenRequest
            {
                Tenant = NplnNames.CurrentTenant,
                ExternalIdToken = new Nn.Npln.Auth.V1.ExternalIdToken { NsaIdToken = IssueConsoleIdToken() },
            },
            TenantMetadata());
        return (response.Token.AccessToken, NplnNames.LastSegment(response.Token.User));
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
        _consoleTokenSigner.Dispose();
    }
}
