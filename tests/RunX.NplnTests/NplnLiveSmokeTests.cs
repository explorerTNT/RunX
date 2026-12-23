using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using Google.Protobuf;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Grpc.Net.Client;

namespace RunX.NplnTests;

/// <summary>
/// Проверка развёрнутого сервера снаружи в точности как игра: соединение идёт на адрес сервера,
/// именем сервера (SNI и authority) назван тенант Nintendo, цепочка сертификата проверяется,
/// а несовпадение имени допускается. Так видно, что прокси подбирает запасной сертификат RunX
/// и цепочка Let's Encrypt проходит проверку настоящим TLS-стеком.
/// Запускается только с переменной окружения RUNX_NPLN_LIVE (адрес сервера RunX): иначе тест бездействует.
/// </summary>
public sealed class NplnLiveSmokeTests
{
    private const string TenantHost = "t-dce9377b-lp1.lp1.t.npln.srv.nintendo.net";

    private static readonly Method<Empty, Empty> ValidateToken = new(
        MethodType.Unary,
        "nn.npln.auth.v1.Auth",
        "ValidateToken",
        Marshallers.Create((Func<Empty, byte[]>)(message => message.ToByteArray()), bytes => Empty.Parser.ParseFrom(bytes)),
        Marshallers.Create((Func<Empty, byte[]>)(message => message.ToByteArray()), bytes => Empty.Parser.ParseFrom(bytes)));

    [Fact]
    public async Task ValidateToken_ThroughProxyWithTenantName_AnswersWithRunXHeader()
    {
        var serverAddress = Environment.GetEnvironmentVariable("RUNX_NPLN_LIVE");
        if (string.IsNullOrWhiteSpace(serverAddress))
        {
            return;
        }

        var address = IPAddress.Parse(serverAddress);
        using var handler = new SocketsHttpHandler
        {
            ConnectCallback = async (context, cancellationToken) =>
            {
                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                try
                {
                    await socket.ConnectAsync(address, context.DnsEndPoint.Port, cancellationToken);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            },
            SslOptions = new SslClientAuthenticationOptions
            {
                TargetHost = TenantHost,
                RemoteCertificateValidationCallback = (message, certificate, chain, errors) =>
                    errors == SslPolicyErrors.None || errors == SslPolicyErrors.RemoteCertificateNameMismatch,
            },
        };
        using var channel = GrpcChannel.ForAddress("https://" + TenantHost, new GrpcChannelOptions { HttpHandler = handler });
        using var call = channel.CreateCallInvoker().AsyncUnaryCall(
            ValidateToken,
            null,
            new CallOptions(new Metadata { { "npln-tenant-id", NplnTestServer.TenantId } }),
            new Empty());

        var headers = await call.ResponseHeadersAsync;
        Assert.Equal("Unary", headers.GetValue("npln-grpc-type"));
        await call;
    }
}
