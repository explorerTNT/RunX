using RunX.Protocol.Domain;

namespace RunX.ProtocolTests;

/// <summary>
/// Собственные тестовые сообщения RMC: запросы и ответы одного синтетического протокола.
/// </summary>
internal static class RmcTestData
{
    /// <summary>Номер протокола в тестах.</summary>
    public const ushort TestProtocol = 0x21;

    /// <summary>Номер метода в тестах.</summary>
    public const uint TestMethod = 7;

    /// <summary>Создаёт запрос к тестовому протоколу.</summary>
    public static RmcMessage Request(ushort callId, params byte[] payload) =>
        RmcMessage.CreateRequest(TestSupport.SwitchSettings, TestProtocol, TestMethod, callId, payload);

    /// <summary>Создаёт успешный ответ на запрос с заданным номером вызова.</summary>
    public static RmcMessage Success(ushort callId, params byte[] payload) =>
        RmcMessage.CreateSuccess(TestSupport.SwitchSettings, TestProtocol, TestMethod, callId, payload);

    /// <summary>Кодирует сообщение кодировщиком сервисов по умолчанию.</summary>
    public static byte[] Encode(RmcMessage message) => TestSupport.Services.RmcEncoder.Encode(message);
}
