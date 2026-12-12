using RunX.Protocol.Domain;

namespace RunX.IntegrationTests.Support;

/// <summary>
/// Собственные сообщения RMC для сквозных тестов: запросы синтетического протокола.
/// </summary>
internal static class TestMessages
{
    /// <summary>Номер протокола в сквозных тестах.</summary>
    public const ushort TestProtocol = 0x31;

    /// <summary>Номер метода в сквозных тестах.</summary>
    public const uint TestMethod = 3;

    /// <summary>Создаёт запрос к тестовому протоколу с настройками стенда.</summary>
    public static RmcMessage Request(NexSettings settings, ushort callId, params byte[] payload) =>
        RmcMessage.CreateRequest(settings, TestProtocol, TestMethod, callId, payload);
}
