using Google.Protobuf;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Grpc.Net.Client;

namespace RunX.NplnTests;

/// <summary>
/// Проверка развёрнутого сервера снаружи: запрос идёт через публичный сертификат и обратный прокси
/// так же, как от игры, с именем тенанта Nintendo в authority. Запускается только с переменной
/// окружения RUNX_NPLN_LIVE (имя сервера RunX): в обычном прогоне тест бездействует.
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
    public async Task ValidateToken_ThroughProxyWithTenantAuthority_AnswersWithRunXHeader()
    {
        var address = Environment.GetEnvironmentVariable("RUNX_NPLN_LIVE");
        if (string.IsNullOrWhiteSpace(address))
        {
            return;
        }

        using var channel = GrpcChannel.ForAddress("https://" + address);
        using var call = channel.CreateCallInvoker().AsyncUnaryCall(
            ValidateToken,
            TenantHost,
            new CallOptions(new Metadata { { "npln-tenant-id", NplnTestServer.TenantId } }),
            new Empty());

        Assert.Equal("Unary", (await call.ResponseHeadersAsync).GetValue("npln-grpc-type"));
        await call;
    }
}
