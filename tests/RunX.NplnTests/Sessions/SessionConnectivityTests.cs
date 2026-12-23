using System.Buffers.Binary;
using System.Buffers.Text;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Grpc.Core;
using Microsoft.Extensions.Configuration;
using Nn.Npln.Errdetails;
using Nn.Npln.Matchmaking.V1;
using RunX.Npln.Adapters.Sessions;
using RunX.Npln.Domain;

namespace RunX.NplnTests.Sessions;

/// <summary>Первый вызов игры после входа: измерение задержки, обход NAT и открытый ключ проверки.</summary>
public sealed class SessionConnectivityTests
{
    [Fact]
    public async Task ListLatencyMeasurementServers_ReturnsSevenCandidatesOfOwnServer()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Npln:Sessions:LatencyHost"] = "latency.runx.test",
            ["Npln:Sessions:LatencyPort"] = "3479",
            ["Npln:Sessions:StunPort"] = "0",
        }).Build();
        await using var host = await SessionTestHost.StartAsync(configuration: configuration);
        using var channel = host.CreateChannel();

        using var call = new GameSessionService.GameSessionServiceClient(channel).ListLatencyMeasurementServersAsync(
            new ListLatencyMeasurementServersRequest { Parent = NplnNames.CurrentTenant }, NplnTestServer.TenantMetadata());
        Assert.Equal("Unary", (await call.ResponseHeadersAsync).GetValue("npln-grpc-type"));
        var response = await call;

        Assert.Equal(7, response.LatencyMeasurementServers.Count);
        var first = response.LatencyMeasurementServers[0];
        Assert.Equal(NplnTestServer.TenantResource + "/latencyMeasurementServers/eu-01-udp", first.Name);
        Assert.Equal("europe-central2", first.Region);
        Assert.Equal("latency.runx.test", first.Host);
        Assert.Equal(3479, first.Port);
        Assert.Equal(LatencyMeasurementServer.Types.Protocol.Udp, first.Protocol);
        Assert.Equal("au-01-udp", NplnNames.LastSegment(response.LatencyMeasurementServers[6].Name));
        Assert.All(response.LatencyMeasurementServers, server => Assert.StartsWith(NplnTestServer.TenantResource + "/latencyMeasurementServers/", server.Name));
    }

    [Fact]
    public async Task Connectivity_WithoutConfiguredServers_AnswersExplicitErrorNotEmptySet()
    {
        await using var host = await SessionTestHost.StartAsync(npln: npln => npln.PublicHost = string.Empty);
        using var channel = host.CreateChannel();
        var client = new GameSessionService.GameSessionServiceClient(channel);
        var metadata = host.Host.Caller;

        var latency = await Assert.ThrowsAsync<RpcException>(() =>
            client.ListLatencyMeasurementServersAsync(new ListLatencyMeasurementServersRequest { Parent = NplnNames.CurrentTenant }, metadata).ResponseAsync);
        Assert.Equal(StatusCode.FailedPrecondition, latency.StatusCode);

        // Пустой набор падает позже в P2P-слое игры без следов в журнале: отказ должен быть здесь.
        var ice = await Assert.ThrowsAsync<RpcException>(() =>
            client.AllocateIceServerSetAsync(new AllocateIceServerSetRequest { Tenant = NplnNames.CurrentTenant }, metadata).ResponseAsync);
        Assert.Equal(StatusCode.FailedPrecondition, ice.StatusCode);
        Assert.Equal(NError.Types.FailedPreconditionDetailCode.FailedPreconditionGeneric, NplnTestServer.ErrorDetail(ice)?.FailedPreconditionDetailCode);
    }

    [Fact]
    public async Task AllocateIceServerSet_WithTurnSecret_ReturnsRestCredentials()
    {
        const string secret = "coturn-static-auth-secret";
        await using var host = await SessionTestHost.StartAsync(sessions: options =>
        {
            options.StunPort = 3478;
            options.TurnHost = "turn.runx.test";
            options.TurnPort = 3479;
            options.TurnSecret = secret;
            options.TurnCredentialLifetime = TimeSpan.FromMinutes(30);
        });
        using var channel = host.CreateChannel();

        var set = await new GameSessionService.GameSessionServiceClient(channel).AllocateIceServerSetAsync(
            new AllocateIceServerSetRequest { Tenant = NplnNames.CurrentTenant }, host.Host.Caller);

        Assert.Equal(NplnTestServer.TenantResource + "/iceServerSets/static", set.Name);
        Assert.Equal(SessionTestHost.RunxHost, set.StunServer.Host);
        Assert.Equal(3478, set.StunServer.Port);
        Assert.Equal(StunServer.Types.Protocol.Udp, set.StunServer.Protocol);
        Assert.NotNull(set.Ttl);
        Assert.Equal(0, set.Ttl.Seconds);
        Assert.Equal(TimeSpan.FromSeconds(90), set.ClientCacheDuration.ToTimeSpan());
        Assert.True(set.UpdateTime is not null);

        // Схема coturn REST: имя "<срок>:<игрок>", пароль base64(HMAC-SHA1(секрет, имя)).
        var turn = Assert.Single(set.TurnServers);
        Assert.Equal("turn.runx.test", turn.Host);
        Assert.Equal(3479, turn.Port);
        Assert.Equal(TurnServer.Types.Protocol.Udp, turn.Protocol);
        var parts = turn.Username.Split(':');
        Assert.Equal(2, parts.Length);
        Assert.Equal(host.Host.UserName, parts[1]);
        var expiry = DateTimeOffset.FromUnixTimeSeconds(long.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture));
        Assert.InRange(expiry - DateTime.UtcNow, TimeSpan.FromMinutes(29), TimeSpan.FromMinutes(31));
        using var mac = new HMACSHA1(Encoding.UTF8.GetBytes(secret));
        Assert.Equal(Convert.ToBase64String(mac.ComputeHash(Encoding.UTF8.GetBytes(turn.Username))), turn.Password);
    }

    [Fact]
    public async Task AllocateIceServerSet_WithoutTurnSecret_ReturnsOnlyStun()
    {
        await using var host = await SessionTestHost.StartAsync(sessions: options => options.TurnHost = "turn.runx.test");
        using var channel = host.CreateChannel();

        var set = await new GameSessionService.GameSessionServiceClient(channel).AllocateIceServerSetAsync(
            new AllocateIceServerSetRequest { Tenant = NplnNames.CurrentTenant }, host.Host.Caller);

        Assert.Equal(SessionTestHost.RunxHost, set.StunServer.Host);
        Assert.Empty(set.TurnServers);
    }

    [Fact]
    public async Task IssuePublicKey_ReturnsJwkThatVerifiesSessionTokens()
    {
        await using var host = await SessionTestHost.StartAsync();
        using var channel = host.CreateChannel();
        var client = new GameSessionService.GameSessionServiceClient(channel);

        using var call = client.IssuePublicKeyAsync(new IssuePublicKeyRequest { Parent = NplnNames.CurrentTenant }, NplnTestServer.TenantMetadata());
        Assert.Equal("Unary", (await call.ResponseHeadersAsync).GetValue("npln-grpc-type"));
        using var jwk = JsonDocument.Parse((await call).Key);
        Assert.Equal("EC", jwk.RootElement.GetProperty("kty").GetString());
        Assert.Equal("P-256", jwk.RootElement.GetProperty("crv").GetString());
        var x = Base64Url.DecodeFromChars(jwk.RootElement.GetProperty("x").GetString()!);
        var y = Base64Url.DecodeFromChars(jwk.RootElement.GetProperty("y").GetString()!);
        Assert.Equal(32, x.Length);
        Assert.Equal(32, y.Length);

        // Опубликованный ключ проверяет подпись токена сессии, который игра получила с комнатой.
        var token = SessionTestRooms.SeatOf(await SessionTestRooms.CreateAsync(channel, host.Host)).IdToken;
        var parts = token.Split('.');
        using var key = ECDsa.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = x, Y = y },
        });
        Assert.True(key.VerifyData(
            Encoding.ASCII.GetBytes(parts[0] + "." + parts[1]),
            Base64Url.DecodeFromChars(parts[2]),
            HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation));

        var foreign = await Assert.ThrowsAsync<RpcException>(() =>
            client.IssuePublicKeyAsync(new IssuePublicKeyRequest { Parent = "tenants/t-other" }, NplnTestServer.TenantMetadata()).ResponseAsync);
        Assert.Equal(StatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(NError.Types.NotFoundDetailCode.NotFoundGeneric, NplnTestServer.ErrorDetail(foreign)?.NotFoundDetailCode);
    }

    [Fact]
    public async Task StunResponder_AnswersBindingRequestWithSameTransactionId()
    {
        await using var host = await SessionTestHost.StartAsync();
        var responder = host.Service<StunResponder>();
        Assert.True(responder.Port > 0);

        using var probe = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var transaction = RandomNumberGenerator.GetBytes(12);
        var request = new byte[20];
        BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(0, 2), 0x0001);
        BinaryPrimitives.WriteUInt32BigEndian(request.AsSpan(4, 4), 0x2112A442);
        transaction.CopyTo(request, 8);
        probe.Send(request, new IPEndPoint(IPAddress.Loopback, responder.Port));
        var reply = await ReceiveAsync(probe);

        // Игра принимает любой ответ от 20 байт, повторяющий её идентификатор транзакции.
        // Здесь 32 байта: заголовок и XOR-MAPPED-ADDRESS для IPv4.
        Assert.Equal(32, reply.Length);
        Assert.Equal(0x0101, BinaryPrimitives.ReadUInt16BigEndian(reply.AsSpan(0, 2)));
        Assert.Equal(transaction, reply.AsSpan(8, 12).ToArray());
        Assert.Equal(0x0020, BinaryPrimitives.ReadUInt16BigEndian(reply.AsSpan(20, 2)));
        var mappedPort = BinaryPrimitives.ReadUInt16BigEndian(reply.AsSpan(26, 2)) ^ 0x2112;
        Assert.Equal(((IPEndPoint)probe.Client.LocalEndPoint!).Port, mappedPort);

        var junk = await ReceiveJunkAsync(probe, responder.Port);
        Assert.Null(junk);
        Assert.Equal(1, responder.Dropped);
        Assert.Equal(1, responder.Answered);
    }

    private static async Task<byte[]> ReceiveAsync(UdpClient probe)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var result = await probe.ReceiveAsync(limit.Token);
        return result.Buffer;
    }

    private static async Task<byte[]?> ReceiveJunkAsync(UdpClient probe, int port)
    {
        probe.Send([0xFF, 0xFF, 0xFF, 0xFF], new IPEndPoint(IPAddress.Loopback, port));
        try
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromMilliseconds(400));
            var result = await probe.ReceiveAsync(limit.Token);
            return result.Buffer;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }
}
