using RunX.Protocol.Domain;

namespace RunX.ProtocolTests;

/// <summary>
/// Побайтовые проверки кодирования сообщений RMC. Сообщение: префикс длины u32, затем байт протокола
/// (старший бит 0x80 означает запрос; значение 0x7F является escape-кодом, после которого идёт u16),
/// затем номер вызова, номер метода и тело либо признак успеха и его содержимое.
/// </summary>
public class RmcEncodeTests
{
    private const ushort TestProtocol = 0x11; // собственный номер протокола, не связанный с реальными играми

    private static readonly byte[] SampleBody = [0xDE, 0xAD, 0xBE, 0xEF];

    private static byte[] Encode(RmcMessage message) => TestSupport.Services.RmcEncoder.Encode(message);

    [Fact]
    public void Encode_Request_WritesLengthProtocolCallIdMethodAndBody()
    {
        var message = RmcMessage.CreateRequest(TestSupport.SwitchSettings, TestProtocol, 1, 5, SampleBody);

        // 0x0D, 0x00, 0x00, 0x00: длина полезной нагрузки 13 = 1 + 4 + 4 + 4.
        // 0x91: номер протокола 0x11 со старшим битом запроса 0x80.
        // 0x05, 0x00, 0x00, 0x00: номер вызова 5.
        // 0x01, 0x00, 0x00, 0x00: номер метода 1.
        // 0xDE, 0xAD, 0xBE, 0xEF: тело.
        Assert.Equal(
            TestSupport.Bytes(
                0x0D, 0x00, 0x00, 0x00,
                0x91,
                0x05, 0x00, 0x00, 0x00,
                0x01, 0x00, 0x00, 0x00,
                0xDE, 0xAD, 0xBE, 0xEF),
            Encode(message));
    }

    [Fact]
    public void Encode_Success_WritesLengthProtocolSuccessCallIdMethodAndBody()
    {
        var message = RmcMessage.CreateSuccess(TestSupport.SwitchSettings, TestProtocol, 7, 9, TestSupport.Bytes(0x01, 0x02, 0x03));

        // 0x0D, 0x00, 0x00, 0x00: длина полезной нагрузки 13 = 1 + 1 + 4 + 4 + 3.
        // 0x11: номер протокола без бита запроса.
        // 0x01: успех (истина).
        // 0x09, 0x00, 0x00, 0x00: номер вызова 9.
        // 0x07, 0x80, 0x00, 0x00: номер метода 7 с установленным битом 0x8000, то есть 0x8007.
        // 0x01, 0x02, 0x03: тело.
        Assert.Equal(
            TestSupport.Bytes(
                0x0D, 0x00, 0x00, 0x00,
                0x11,
                0x01,
                0x09, 0x00, 0x00, 0x00,
                0x07, 0x80, 0x00, 0x00,
                0x01, 0x02, 0x03),
            Encode(message));
    }

    [Fact]
    public void Encode_Error_WritesLengthProtocolFailureResultAndCallId()
    {
        var message = RmcMessage.CreateError(TestSupport.SwitchSettings, TestProtocol, 11, 0x00010002);

        // 0x0A, 0x00, 0x00, 0x00: длина полезной нагрузки 10 = 1 + 1 + 4 + 4.
        // 0x11: номер протокола без бита запроса.
        // 0x00: неуспех (ложь).
        // 0x02, 0x00, 0x01, 0x80: код результата 0x00010002 с битом ошибки, то есть 0x80010002.
        // 0x0B, 0x00, 0x00, 0x00: номер вызова 11.
        Assert.Equal(
            TestSupport.Bytes(
                0x0A, 0x00, 0x00, 0x00,
                0x11,
                0x00,
                0x02, 0x00, 0x01, 0x80,
                0x0B, 0x00, 0x00, 0x00),
            Encode(message));
    }

    [Fact]
    public void Encode_Request_WithEscapedProtocol_WritesEscapeAndU16()
    {
        var message = RmcMessage.CreateRequest(TestSupport.SwitchSettings, 200, 3, 1, ReadOnlyMemory<byte>.Empty);

        // 0x0B, 0x00, 0x00, 0x00: длина полезной нагрузки 11 = 1 + 2 + 4 + 4 (тело пустое).
        // 0xFF: escape-код 0x7F со старшим битом запроса 0x80.
        // 0xC8, 0x00: номер протокола 200 как u16.
        // 0x01, 0x00, 0x00, 0x00: номер вызова 1.
        // 0x03, 0x00, 0x00, 0x00: номер метода 3.
        Assert.Equal(
            TestSupport.Bytes(
                0x0B, 0x00, 0x00, 0x00,
                0xFF, 0xC8, 0x00,
                0x01, 0x00, 0x00, 0x00,
                0x03, 0x00, 0x00, 0x00),
            Encode(message));
    }

    [Fact]
    public void Encode_Success_WithEscapedProtocol_WritesEscapeAndU16()
    {
        var message = RmcMessage.CreateSuccess(TestSupport.SwitchSettings, 0x0123, 1, 2, ReadOnlyMemory<byte>.Empty);

        // 0x0C, 0x00, 0x00, 0x00: длина полезной нагрузки 12 = 1 + 2 + 1 + 4 + 4.
        // 0x7F: escape-код без бита запроса.
        // 0x23, 0x01: номер протокола 0x0123 как u16.
        // 0x01: успех.
        // 0x02, 0x00, 0x00, 0x00: номер вызова 2.
        // 0x01, 0x80, 0x00, 0x00: номер метода 1 с битом 0x8000.
        Assert.Equal(
            TestSupport.Bytes(
                0x0C, 0x00, 0x00, 0x00,
                0x7F, 0x23, 0x01,
                0x01,
                0x02, 0x00, 0x00, 0x00,
                0x01, 0x80, 0x00, 0x00),
            Encode(message));
    }

    [Fact]
    public void Encode_Error_WithEscapedProtocol_WritesEscapeAndU16()
    {
        var message = RmcMessage.CreateError(TestSupport.SwitchSettings, 0xFFFF, 4, 2);

        // 0x0C, 0x00, 0x00, 0x00: длина полезной нагрузки 12 = 1 + 2 + 1 + 4 + 4.
        // 0x7F: escape-код; 0xFF, 0xFF: номер протокола 0xFFFF как u16.
        // 0x00: неуспех.
        // 0x02, 0x00, 0x00, 0x80: код результата 2 с битом ошибки, то есть 0x80000002.
        // 0x04, 0x00, 0x00, 0x00: номер вызова 4.
        Assert.Equal(
            TestSupport.Bytes(
                0x0C, 0x00, 0x00, 0x00,
                0x7F, 0xFF, 0xFF,
                0x00,
                0x02, 0x00, 0x00, 0x80,
                0x04, 0x00, 0x00, 0x00),
            Encode(message));
    }

    [Fact]
    public void Encode_RequestWithoutBody_WritesNineBytes()
    {
        var message = RmcMessage.CreateRequest(TestSupport.SwitchSettings, TestProtocol, 1, 1, ReadOnlyMemory<byte>.Empty);

        // 0x09, 0x00, 0x00, 0x00: длина полезной нагрузки 9 = 1 + 4 + 4 (тело пустое).
        Assert.Equal(
            TestSupport.Bytes(0x09, 0x00, 0x00, 0x00, 0x91, 0x01, 0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00),
            Encode(message));
    }

    [Fact]
    public void Encode_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => TestSupport.Services.RmcEncoder.Encode(null!));
    }
}
