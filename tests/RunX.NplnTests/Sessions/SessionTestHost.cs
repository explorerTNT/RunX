using Grpc.Net.Client;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nn.Npln.Auth.V1;
using Nn.Npln.Matchmaking.V1;
using RunX.ConsoleServices.Domain;
using RunX.Identity.Domain;
using RunX.Npln.Adapters.Sessions;
using RunX.Npln;
using RunX.Npln.Domain;

namespace RunX.NplnTests.Sessions;

/// <summary>
/// Тестовый сервер NPLN с группой сессий и игроками в нём. Паузы потоков убраны, уборка частая,
/// UDP-отвеччик занимает свободный порт, а публичное имя сервера RunX задано явно.
/// </summary>
public sealed class SessionTestHost : IAsyncDisposable
{
    public const string RunxHost = "runx.test";

    public const int RunxSessionPort = 7575;

    private readonly NplnTestServer _server;
    private readonly List<SessionTestPlayer?> _players = [];

    private SessionTestHost(NplnTestServer server, IServiceProvider services, SessionTestPlayer host)
    {
        _server = server;
        Services = services;
        Host = host;
        _players.Add(host);
    }

    /// <summary>Провайдер служб тестового сервера: порты приёма результатов, отвеччик STUN, состояние.</summary>
    public IServiceProvider Services { get; }

    /// <summary>Первый игрок: профиль консоли тестового сервера.</summary>
    public SessionTestPlayer Host { get; }

    /// <summary>Игрок по номеру; нулевой это хост.</summary>
    public SessionTestPlayer Player(int index) => _players[index]!;

    /// <summary>
    /// Запускает сервер. Настройки группы передаются делегатом или готовой конфигурацией,
    /// настройки Npln (публичное имя, порт) делегатом.
    /// </summary>
    public static async Task<SessionTestHost> StartAsync(
        Action<NplnSessionsOptions>? sessions = null,
        Action<NplnOptions>? npln = null,
        IConfiguration? configuration = null)
    {
        IServiceProvider? services = null;
        var server = await NplnTestServer.StartAsync(
            collection =>
            {
                collection.Configure<NplnOptions>(options =>
                {
                    options.PublicHost = RunxHost;
                    options.PublicSessionPort = RunxSessionPort;
                    npln?.Invoke(options);
                });
                if (configuration is null)
                {
                    collection.AddSessionsNpln(options =>
                    {
                        options.TrackPause = TimeSpan.Zero;
                        options.SweepInterval = TimeSpan.FromMilliseconds(100);
                        options.DocumentRefreshInterval = TimeSpan.FromMilliseconds(250);
                        options.StunPort = 0;
                        sessions?.Invoke(options);
                    });
                }
                else
                {
                    collection.AddSessionsNpln(configuration);
                }
            },
            app =>
            {
                app.MapSessionsNpln(0);
                services = app.Services;
            }).ConfigureAwait(false);
        var signedIn = await server.SignInAsync().ConfigureAwait(false);
        return new SessionTestHost(server, services!, new SessionTestPlayer(signedIn.AccessToken, signedIn.UserName));
    }

    /// <summary>Добавляет игрока: новый привязанный профиль консоли и вход в тенант.</summary>
    public async Task<SessionTestPlayer> AddPlayerAsync(int index)
    {
        var externalId = (index + 1).ToString("x16");
        await _server.Accounts.TryAddUserAsync(
            BaasUser.CreateLinked(
                externalId,
                new AccountId(0x5A5A5A5A5A5A5A5AUL + (ulong)index),
                $"runx:na:{(index + 1):x16}",
                $"SW-0000-0000-{index:0000}",
                DateTimeOffset.UnixEpoch),
            CancellationToken.None).ConfigureAwait(false);
        using var channel = _server.CreateChannel();
        var response = await new Auth.AuthClient(channel).IssuePrearrangedUserTokenAsync(
            new IssuePrearrangedUserTokenRequest
            {
                Tenant = NplnNames.CurrentTenant,
                UserIndex = 0,
                ExternalIdToken = new ExternalIdToken { NsaIdToken = _server.IssueConsoleIdToken(externalId) },
            },
            NplnTestServer.TenantMetadata()).ConfigureAwait(false);
        var player = new SessionTestPlayer(response.Token.AccessToken, NplnNames.LastSegment(response.Token.User));
        while (_players.Count <= index)
        {
            _players.Add(null);
        }

        _players[index] = player;
        return player;
    }

    /// <summary>Готовит игроков с номерами от 1 до count и возвращает их.</summary>
    public async Task<SessionTestPlayer[]> GuestsAsync(int count)
    {
        var guests = new List<SessionTestPlayer>(count);
        for (var index = 1; index <= count; index++)
        {
            guests.Add(await AddPlayerAsync(index).ConfigureAwait(false));
        }

        return guests.ToArray();
    }

    public T Service<T>() where T : class => Services.GetRequiredService<T>();

    public GrpcChannel CreateChannel() => _server.CreateChannel();

    public ValueTask DisposeAsync() => _server.DisposeAsync();
}
