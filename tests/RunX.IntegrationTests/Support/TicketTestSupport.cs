using RunX.Protocol;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.IntegrationTests.Support;

/// <summary>
/// Помощники сквозных проверок билета: данные защищённой точки и сборка двух точек,
/// выдачи и защищённой, на настоящем транспорте. Все значения синтетические.
/// </summary>
internal static class TicketTestSupport
{
    /// <summary>PID защищённой точки.</summary>
    public const ulong SecurePid = 1;

    /// <summary>PID пользователя.</summary>
    public const ulong UserPid = 1000000007;

    /// <summary>Пароль защищённой точки, придуманный для тестов.</summary>
    public const string SecurePassword = "integration-test-secure-password";

    /// <summary>Пароль другой защищённой точки: имитирует чужой ключ.</summary>
    public const string OtherSecurePassword = "another-integration-secure-password";

    /// <summary>Имя пользователя в запросах входа.</summary>
    public const string Username = "integration-player";

    /// <summary>Имя сервера в ответе входа.</summary>
    public const string ServerName = "RunX integration";

    /// <summary>Тип публичной станции в ответе Register защищённой точки.</summary>
    public const byte PublicStationType = 3;

    /// <summary>Срок действия билета.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    /// <summary>Ключ шифрования билета клиента: 16 синтетических байт.</summary>
    public static byte[] SourceKey { get; } = Convert.FromHexString("00112233445566778899aabbccddeeff");

    /// <summary>Адрес защищённой точки: адрес из блока, зарезервированного для документации.</summary>
    public static readonly StationUrl SecureStation = StationUrl.Parse("prudp:/address=203.0.113.9;port=60003");

    /// <summary>Настройки защищённой точки со стандартным сроком действия билета.</summary>
    public static SecureEndpointOptions SecureOptions() => new()
    {
        Account = new SecureAccount(SecurePid, SecurePassword),
        TicketLifetime = Lifetime,
    };

    /// <summary>Настройки точки выдачи для заданного пароля защищённой точки.</summary>
    public static TicketGrantingOptions GrantingOptions(ILoginAuthorizer authorizer, string securePassword) => new()
    {
        Secure = new SecureAccount(SecurePid, securePassword),
        SecureStationUrl = SecureStation,
        ServerName = ServerName,
        Authorizer = authorizer,
    };

    /// <summary>
    /// Запускает точку выдачи: подключение без билета, протокол выдачи билетов подключён.
    /// </summary>
    public static Task<IntegrationHarness> StartGrantingAsync(
        ILoginAuthorizer? authorizer = null,
        IProtocolClock? clock = null,
        string securePassword = SecurePassword) =>
        IntegrationHarness.StartAsync(
            configure: (server, services, effectiveClock, log) => server.RegisterHandler(
                ProtocolIds.TicketGranting,
                new TicketGrantingHandler(
                    services, GrantingOptions(authorizer ?? new FakeLoginAuthorizer(), securePassword), effectiveClock, log)),
            clock: clock);

    /// <summary>
    /// Запускает защищённую точку с настоящей проверкой билета и протоколом защищённого
    /// соединения.
    /// </summary>
    public static Task<IntegrationHarness> StartSecureAsync(
        IProtocolClock? clock = null,
        Action<NexServer>? configureServer = null,
        Func<NexServerOptions>? createServerOptions = null)
    {
        var options = SecureOptions();
        return IntegrationHarness.StartAsync(
            createServerOptions: createServerOptions,
            createTicketValidator: (services, effectiveClock) => new KerberosTicketValidator(
                services.Settings, options, services.Streams, services.Kerberos, effectiveClock),
            configure: (server, services, _, _) =>
            {
                server.RegisterHandler(
                    ProtocolIds.SecureConnection,
                    ProtocolModule.CreateSecureConnectionHandler(
                        services,
                        new SecureConnectionOptions { PublicStationType = PublicStationType, IncludePublicAddress = true }));
                configureServer?.Invoke(server);
            },
            clock: clock);
    }
}
