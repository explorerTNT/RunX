using System.Buffers.Binary;
using RunX.Protocol.Domain;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки границ кодирования RMC: переход на escape-код номера протокола, уведомление,
/// ответ NotImplemented и принудительный бит ошибки.
/// </summary>
public class RmcEncodeBoundaryTests
{
    private const ushort TestProtocol = 0x11;

    [Theory]
    [InlineData(0x7F, true, 0xFF, false)] // 0x7F меньше 0x80: пишется одним байтом (со старшим битом запроса)
    [InlineData(0x80, true, 0xFF, true)] // начиная с 0x80 пишется escape-код и u16
    [InlineData(0x7F, false, 0x7F, false)]
    [InlineData(0x80, false, 0x7F, true)]
    [InlineData(0xFFFF, false, 0x7F, true)]
    public void Encode_ProtocolBoundary_UsesEscapeFrom0x80(ushort protocol, bool isRequest, byte protocolByte, bool escaped)
    {
        var message = isRequest
            ? RmcMessage.CreateRequest(TestSupport.SwitchSettings, protocol, 1, 1, ReadOnlyMemory<byte>.Empty)
            : RmcMessage.CreateSuccess(TestSupport.SwitchSettings, protocol, 1, 1, ReadOnlyMemory<byte>.Empty);

        var bytes = TestSupport.Services.RmcEncoder.Encode(message);

        // Байт протокола: номер либо escape-код 0x7F, плюс старший бит 0x80 для запроса.
        Assert.Equal(protocolByte, bytes[4]);

        // Длина полезной нагрузки меняется на 2 байта в зависимости от наличия u16 с номером протокола:
        // запрос без тела занимает 9 байт, успешный ответ без тела 10 байт.
        var expectedLength = isRequest ? 9 + (escaped ? 2 : 0) : 10 + (escaped ? 2 : 0);
        Assert.Equal((uint)expectedLength, BinaryPrimitives.ReadUInt32LittleEndian(bytes));
        if (escaped)
        {
            Assert.Equal(protocol, BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(5)));
        }
        else
        {
            // Без escape номер протокола целиком находится в байте протокола (без бита запроса).
            Assert.Equal(protocol, (ushort)(bytes[4] & 0x7F));
        }
    }

    [Fact]
    public void Encode_Notification_IsRequestToNotificationProtocol()
    {
        var callId = RmcMessage.NotificationCallIdBase + 1;
        var message = RmcMessage.CreateNotification(TestSupport.SwitchSettings, callId, TestSupport.Bytes(0x00));

        Assert.Equal(RmcMode.Request, message.Mode);
        Assert.Equal(ProtocolIds.Notifications, message.Protocol);
        Assert.Equal(RmcMessage.NotificationMethod, message.Method);
        Assert.Equal(callId, message.CallId);

        // 0x0A, 0x00, 0x00, 0x00: длина полезной нагрузки 10 = 1 + 4 + 4 + 1.
        // 0x8E: номер протокола уведомлений 0x0E со старшим битом запроса 0x80.
        // 0x01, 0x00, 0xFE, 0xFF: номер вызова 0xFFFE0001.
        // 0x01, 0x00, 0x00, 0x00: номер метода 1.
        // 0x00: тело.
        Assert.Equal(
            TestSupport.Bytes(
                0x0A, 0x00, 0x00, 0x00,
                0x8E,
                0x01, 0x00, 0xFE, 0xFF,
                0x01, 0x00, 0x00, 0x00,
                0x00),
            TestSupport.Services.RmcEncoder.Encode(message));
    }

    [Fact]
    public void Encode_NotImplemented_IsErrorWithCoreNotImplemented()
    {
        var message = RmcMessage.CreateNotImplemented(TestSupport.SwitchSettings, TestProtocol, 21);

        Assert.Equal(RmcMode.Response, message.Mode);
        Assert.True(message.IsError);
        Assert.Equal(TestProtocol, message.Protocol);
        Assert.Equal(21u, message.CallId);
        Assert.Equal(ResultCodes.CoreNotImplemented | NexResult.ErrorMask, message.Result);

        // 0x0A, 0x00, 0x00, 0x00: длина полезной нагрузки 10.
        // 0x11: протокол; 0x00: неуспех.
        // 0x02, 0x00, 0x01, 0x80: код 0x00010002 с битом ошибки.
        // 0x15, 0x00, 0x00, 0x00: номер вызова 21.
        Assert.Equal(
            TestSupport.Bytes(
                0x0A, 0x00, 0x00, 0x00,
                0x11,
                0x00,
                0x02, 0x00, 0x01, 0x80,
                0x15, 0x00, 0x00, 0x00),
            TestSupport.Services.RmcEncoder.Encode(message));
    }

    [Fact]
    public void CreateError_ForcesErrorBit()
    {
        var withoutBit = RmcMessage.CreateError(TestSupport.SwitchSettings, TestProtocol, 1, 0x0003006B);
        var withBit = RmcMessage.CreateError(TestSupport.SwitchSettings, TestProtocol, 1, 0x8003006B);

        Assert.Equal(0x8003006Bu, withoutBit.Result);
        Assert.Equal(0x8003006Bu, withBit.Result);
        Assert.True(withoutBit.IsError);
        Assert.True(withBit.IsError);
    }

    [Fact]
    public void Factories_KeepModeAndFields()
    {
        var settings = TestSupport.SwitchSettings;
        var request = RmcMessage.CreateRequest(settings, TestProtocol, 3, 4, ReadOnlyMemory<byte>.Empty);
        var success = RmcMessage.CreateSuccess(settings, TestProtocol, 5, 6, ReadOnlyMemory<byte>.Empty);

        Assert.Equal(RmcMode.Request, request.Mode);
        Assert.False(request.IsError);
        Assert.Equal(3u, request.Method);
        Assert.Equal(4u, request.CallId);
        Assert.Equal(RmcMode.Response, success.Mode);
        Assert.False(success.IsError);
        Assert.Equal(5u, success.Method);
        Assert.Equal(6u, success.CallId);
    }

    [Fact]
    public void CreateRequest_NullSettings_Throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => RmcMessage.CreateRequest(null!, TestProtocol, 1, 1, ReadOnlyMemory<byte>.Empty));
    }
}
