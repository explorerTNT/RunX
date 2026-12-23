using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Nn.Npln.Matchmaking.V1;
using RunX.Npln.Domain;
using RunX.Npln.Domain.Sessions;
using RunX.Npln.Ports.Sessions;

namespace RunX.Npln.Adapters.Sessions;

/// <summary>
/// Измерение задержки, обход NAT и открытый ключ проверки. Оба первых вызова игра делает
/// на GameSessionService. Адреса отдаются только своего сервера RunX, а без настроенных
/// STUN-серверов AllocateIceServerSet отвечает явной ошибкой: пустой набор падает позже
/// в P2P-слое игры без следов в журнале.
/// </summary>
public sealed class NplnConnectivityCommands(NplnTenant tenant, NplnSessionEndpoints endpoints, NplnSessionsOptions options, INplnSessionSigner signer, TimeProvider clock)
{
    /// <summary>Имя набора ICE в ответе: игра разбирает его как iceServerSets/{name}.</summary>
    private const string IceServerSetName = "static";

    private static readonly TimeSpan ClientCache = TimeSpan.FromSeconds(90);

    public Task<ListLatencyMeasurementServersResponse> ListLatencyAsync(ListLatencyMeasurementServersRequest request, ServerCallContext context)
    {
        _ = NplnCalls.From(context);
        var tenantName = RequireTenant(request.Parent);
        if (string.IsNullOrWhiteSpace(endpoints.LatencyHost))
        {
            throw NplnRefusals.ToRpc(NplnRefusals.NotConfigured("latency measurement server"));
        }

        var response = new ListLatencyMeasurementServersResponse();
        foreach (var (suffix, region) in NplnLatencyCandidates.All)
        {
            response.LatencyMeasurementServers.Add(new LatencyMeasurementServer
            {
                Name = NplnSessionNames.LatencyServer(tenantName, suffix),
                Region = region,
                Host = endpoints.LatencyHost,
                Port = endpoints.LatencyPort,
                Protocol = LatencyMeasurementServer.Types.Protocol.Udp,
            });
        }

        return Task.FromResult(response);
    }

    /// <summary>
    /// Форма ответа снята с настоящей службы: STUN, TURN с временными учётными данными, ttl
    /// присутствует, но пуст, кэш клиента 90 секунд. Без секрета TURN выдаётся один STUN.
    /// </summary>
    public Task<IceServerSet> AllocateIceAsync(AllocateIceServerSetRequest request, ServerCallContext context)
    {
        var call = NplnCalls.RequireUser(context);
        var tenantName = RequireTenant(request.Tenant);
        if (!endpoints.HasStun)
        {
            throw NplnRefusals.ToRpc(NplnRefusals.NotConfigured("STUN server"));
        }

        var set = new IceServerSet
        {
            Name = NplnSessionNames.IceServerSet(tenantName, IceServerSetName),
            StunServer = new StunServer { Host = endpoints.StunHost, Port = endpoints.StunPort, Protocol = StunServer.Types.Protocol.Udp },
            Ttl = new Duration(),
            UpdateTime = Timestamp.FromDateTimeOffset(clock.GetUtcNow()),
            ClientCacheDuration = Duration.FromTimeSpan(ClientCache),
        };
        if (endpoints.HasTurn)
        {
            // Учётные данные выпускаются для вызывающего, кого бы ни назвал запрос.
            var (username, password) = NplnTurnCredentials.Issue(
                endpoints.TurnSecret, call.UserName!, clock.GetUtcNow().Add(options.TurnCredentialLifetime));
            set.TurnServers.Add(new TurnServer
            {
                Host = endpoints.TurnHost,
                Port = endpoints.TurnPort,
                Protocol = TurnServer.Types.Protocol.Udp,
                Username = username,
                Password = password,
            });
        }

        return Task.FromResult(set);
    }

    /// <summary>Открытый ключ проверки токенов группы сессий в виде JWK.</summary>
    public Task<IssuePublicKeyResponse> IssuePublicKeyAsync(IssuePublicKeyRequest request, ServerCallContext context)
    {
        _ = NplnCalls.From(context);
        RequireTenant(request.Parent);
        return Task.FromResult(new IssuePublicKeyResponse { Key = signer.PublicJwk });
    }

    private string RequireTenant(string? parent)
    {
        var resolved = NplnNames.ResolveTenant(parent, tenant);
        if (!NplnNames.IsTenant(resolved, tenant))
        {
            throw NplnRefusals.ToRpc(NplnRefusals.Missing("Tenant", parent ?? string.Empty));
        }

        return resolved;
    }
}
