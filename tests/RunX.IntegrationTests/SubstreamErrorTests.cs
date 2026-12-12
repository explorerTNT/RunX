using RunX.IntegrationTests.Support;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.IntegrationTests;

/// <summary>
/// Сквозная проверка видимости ошибки чтения во вложенном потоке: запрос со структурой
/// в рамке читается обработчиком, а порча внутри рамки получает от сервера отказ, а не успех
/// с недочитанными полями.
/// </summary>
public class SubstreamErrorTests
{
    [Fact]
    public async Task StructureInRequest_IsAnsweredWithItsFields()
    {
        await using var harness = await IntegrationHarness.StartAsync(
            configure: (server, _, _, _) => server.RegisterHandler(TestMessages.TestProtocol, new StructureReadingHandler()));
        using var client = await harness.ConnectClientAsync();
        await client.ConnectAsync([]);

        // Рамка уровня: версия 0, длина тела 8, внутри Offset = 5 и Size = 10.
        byte[] body = [0x00, 0x08, 0x00, 0x00, 0x00, 0x05, 0x00, 0x00, 0x00, 0x0A, 0x00, 0x00, 0x00];

        var result = await client.CallAsync(1, TestMessages.Request(harness.Services.Settings, 8, body));

        Assert.Null(result.ParseError);
        Assert.False(result.Response!.IsError);
        Assert.Equal(
            new byte[] { 0x05, 0x00, 0x00, 0x00, 0x0A, 0x00, 0x00, 0x00 },
            result.Response.Body.ToArray());
    }

    [Fact]
    public async Task CorruptSubstreamInRequest_IsAnsweredWithError()
    {
        await using var harness = await IntegrationHarness.StartAsync(
            configure: (server, _, _, _) => server.RegisterHandler(TestMessages.TestProtocol, new StructureReadingHandler()));
        using var client = await harness.ConnectClientAsync();
        await client.ConnectAsync([]);

        // Длина тела уровня 4 байта, а второе поле стоит за этой границей: вложенный поток
        // обрывается на чтении Size. Ошибка доходит до корневого потока обработчика.
        byte[] body = [0x00, 0x04, 0x00, 0x00, 0x00, 0x05, 0x00, 0x00, 0x00];

        var result = await client.CallAsync(1, TestMessages.Request(harness.Services.Settings, 9, body));

        Assert.Null(result.ParseError);
        Assert.True(result.Response!.IsError);
        Assert.Equal(ResultCodes.CoreInvalidArgument | NexResult.ErrorMask, result.Response.Result);
        Assert.Equal(9u, result.Response.CallId);

        // Соединение продолжает работать: следующий корректный запрос получает ответ.
        byte[] valid = [0x00, 0x08, 0x00, 0x00, 0x00, 0x05, 0x00, 0x00, 0x00, 0x0A, 0x00, 0x00, 0x00];
        var next = await client.CallAsync(2, TestMessages.Request(harness.Services.Settings, 10, valid));
        Assert.False(next.Response!.IsError);
    }
}
