using RunX.Protocol;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.IntegrationTests.Support;

/// <summary>
/// Билет, полученный клиентом на точке выдачи: то, что клиент хранит у себя, чтобы потом
/// подключиться к защищённой точке. Расшифровка выполняется так же, как её делает клиент.
/// </summary>
internal sealed class IssuedTicket
{
    /// <summary>PID пользователя из ответа.</summary>
    public required ulong Pid { get; init; }

    /// <summary>Ключ сессии из билета клиента.</summary>
    public required byte[] SessionKey { get; init; }

    /// <summary>Билет сервера, вложенный в билет клиента.</summary>
    public required byte[] ServerBlob { get; init; }

    /// <summary>Читает плоский ответ Login и LoginEx и расшифровывает билет ключом источника.</summary>
    public static IssuedTicket ReadLogin(ReadOnlyMemory<byte> body, ProtocolServices services)
    {
        var reader = services.Streams.CreateReader(body, services.Settings);
        var result = reader.ReadU32();
        var pid = reader.ReadPid();
        var ticket = reader.ReadBuffer().ToArray();

        // Данные подключения идут структурой в рамке: версия уровня и блоб с полем длины.
        _ = reader.ReadU8();
        _ = reader.ReadBuffer();
        _ = reader.ReadString();
        var sourceKey = reader.ReadString();
        Assert.False(reader.HasError);

        Assert.Equal(ResultCodes.CoreSuccess, result);
        return Unwrap(ticket, pid, sourceKey, services);
    }

    /// <summary>Читает ответ LoginWithContext и расшифровывает билет ключом источника.</summary>
    public static IssuedTicket ReadWithContext(ReadOnlyMemory<byte> body, ProtocolServices services)
    {
        var reader = services.Streams.CreateReader(body, services.Settings);
        Assert.Equal(LoginWithContextResponse.StructureVersion, reader.ReadU8());
        var content = reader.ReadSubstream();
        var pid = content.ReadPid();
        var ticket = content.ReadBuffer().ToArray();
        _ = content.ReadStationUrl();
        _ = content.ReadDateTime();
        _ = content.ReadString();
        var sourceKey = content.ReadString();
        Assert.False(content.HasError);

        return Unwrap(ticket, pid, sourceKey, services);
    }

    /// <summary>
    /// Собирает нагрузку CONNECT: билет сервера и проверочные данные (PID, номер соединения
    /// клиента, контрольное число), зашифрованные ключом сессии.
    /// </summary>
    public byte[] BuildConnectPayload(ProtocolServices services, uint check)
    {
        var request = services.Streams.CreateWriter(services.Settings);
        request.WritePid(Pid);
        request.WriteU32(0x1234);
        request.WriteU32(check);

        var payload = services.Streams.CreateWriter(services.Settings);
        payload.WriteBuffer(ServerBlob);
        payload.WriteBuffer(services.Kerberos.Encrypt(SessionKey, request.Bytes.Span));
        return payload.ToArray();
    }

    private static IssuedTicket Unwrap(byte[] ticket, ulong pid, string sourceKey, ProtocolServices services)
    {
        Assert.True(ClientTicket.TryDecrypt(
            ticket, Convert.FromHexString(sourceKey), services.Settings, services.Streams, services.Kerberos,
            out var clientTicket));

        Assert.Equal(TicketTestSupport.SecurePid, clientTicket!.Target);
        return new IssuedTicket { Pid = pid, SessionKey = clientTicket.SessionKey, ServerBlob = clientTicket.Internal };
    }
}
