using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки разбора сообщений RMC: round-trip всех видов сообщений и чтение «сырых» байтов.
/// </summary>
public class RmcParseTests
{
    private const ushort TestProtocol = 0x11;

    private static readonly byte[] SampleBody = [0xDE, 0xAD, 0xBE, 0xEF];

    private static RmcParseResult Parse(byte[] data) => TestSupport.Services.RmcDecoder.Parse(TestSupport.SwitchSettings, data);

    private static RmcParseResult RoundTrip(RmcMessage message) => Parse(TestSupport.Services.RmcEncoder.Encode(message));

    [Fact]
    public void Request_RoundTrips()
    {
        var message = RmcMessage.CreateRequest(TestSupport.SwitchSettings, TestProtocol, 1, 5, SampleBody);

        var parsed = RoundTrip(message);

        Assert.Null(parsed.Error);
        var actual = parsed.Message!;
        Assert.Equal(RmcMode.Request, actual.Mode);
        Assert.Equal(TestProtocol, actual.Protocol);
        Assert.Equal(1u, actual.Method);
        Assert.Equal(5u, actual.CallId);
        Assert.Equal(SampleBody, actual.Body.ToArray());
        Assert.False(actual.IsError);
    }

    [Fact]
    public void Request_WithEmptyBody_RoundTrips()
    {
        var message = RmcMessage.CreateRequest(TestSupport.SwitchSettings, TestProtocol, 0x1234, 0xFFFFFFFF, ReadOnlyMemory<byte>.Empty);

        var actual = RoundTrip(message).Message!;

        Assert.Equal(0x1234u, actual.Method);
        Assert.Equal(0xFFFFFFFFu, actual.CallId);
        Assert.Equal(0, actual.Body.Length);
    }

    [Fact]
    public void Success_RoundTrips()
    {
        var message = RmcMessage.CreateSuccess(TestSupport.SwitchSettings, TestProtocol, 7, 9, TestSupport.Bytes(0x01, 0x02, 0x03));

        var parsed = RoundTrip(message);

        Assert.Null(parsed.Error);
        var actual = parsed.Message!;
        Assert.Equal(RmcMode.Response, actual.Mode);
        Assert.Equal(TestProtocol, actual.Protocol);

        // Бит 0x8000, добавленный к номеру метода при записи, при чтении снимается.
        Assert.Equal(7u, actual.Method);
        Assert.Equal(9u, actual.CallId);
        Assert.Equal(new byte[] { 0x01, 0x02, 0x03 }, actual.Body.ToArray());
        Assert.False(actual.IsError);
    }

    [Fact]
    public void Success_WithEmptyBody_RoundTrips()
    {
        var message = RmcMessage.CreateSuccess(TestSupport.SwitchSettings, TestProtocol, 1, 1, ReadOnlyMemory<byte>.Empty);

        var actual = RoundTrip(message).Message!;

        Assert.Equal(RmcMode.Response, actual.Mode);
        Assert.Equal(0, actual.Body.Length);
    }

    [Fact]
    public void Error_RoundTrips()
    {
        var message = RmcMessage.CreateError(TestSupport.SwitchSettings, TestProtocol, 11, 0x00010002);

        var parsed = RoundTrip(message);

        Assert.Null(parsed.Error);
        var actual = parsed.Message!;
        Assert.Equal(RmcMode.Response, actual.Mode);
        Assert.Equal(TestProtocol, actual.Protocol);
        Assert.True(actual.IsError);
        Assert.Equal(11u, actual.CallId);

        // Бит ошибки в коде результата сохраняется.
        Assert.Equal(0x80010002u, actual.Result);
        Assert.Equal(0u, actual.Method);
        Assert.Equal(0, actual.Body.Length);
    }

    [Fact]
    public void NotImplemented_RoundTrips()
    {
        var message = RmcMessage.CreateNotImplemented(TestSupport.SwitchSettings, TestProtocol, 21);

        var actual = RoundTrip(message).Message!;

        Assert.Equal(RmcMode.Response, actual.Mode);
        Assert.True(actual.IsError);
        Assert.Equal(ResultCodes.CoreNotImplemented | NexResult.ErrorMask, actual.Result);
        Assert.Equal(21u, actual.CallId);
    }

    [Fact]
    public void Notification_RoundTrips()
    {
        var message = RmcMessage.CreateNotification(TestSupport.SwitchSettings, RmcMessage.NotificationCallIdBase + 7, TestSupport.Bytes(0xAA));

        var actual = RoundTrip(message).Message!;

        Assert.Equal(RmcMode.Request, actual.Mode);
        Assert.Equal(ProtocolIds.Notifications, actual.Protocol);
        Assert.Equal(RmcMessage.NotificationMethod, actual.Method);
        Assert.Equal(RmcMessage.NotificationCallIdBase + 7, actual.CallId);
        Assert.Equal(new byte[] { 0xAA }, actual.Body.ToArray());
    }

    [Theory]
    [InlineData(0x80)]
    [InlineData(200)]
    [InlineData(0xFFFF)]
    public void EscapedProtocol_RoundTripsForRequestAndResponses(ushort protocol)
    {
        var settings = TestSupport.SwitchSettings;
        RmcMessage[] messages =
        [
            RmcMessage.CreateRequest(settings, protocol, 3, 1, SampleBody),
            RmcMessage.CreateSuccess(settings, protocol, 3, 1, SampleBody),
            RmcMessage.CreateError(settings, protocol, 1, 5),
        ];

        foreach (var message in messages)
        {
            var parsed = RoundTrip(message);

            Assert.Null(parsed.Error);
            Assert.Equal(protocol, parsed.Message!.Protocol);
            Assert.Equal(message.Mode, parsed.Message.Mode);
            Assert.Equal(message.CallId, parsed.Message.CallId);
            Assert.Equal(message.IsError, parsed.Message.IsError);
        }
    }

    [Fact]
    public void Parse_StripsOnlySuccessBitFromMethod()
    {
        // Длина 10 = 1 + 1 + 4 + 4; 0x11: протокол; 0x01: успех; вызов 9; метод 0xC007: биты 0x8000 и 0x4000.
        var actual = Parse(
            TestSupport.Bytes(
                0x0A, 0x00, 0x00, 0x00,
                0x11,
                0x01,
                0x09, 0x00, 0x00, 0x00,
                0x07, 0xC0, 0x00, 0x00)).Message!;

        // Снимается только бит 0x8000: остаётся 0x4007.
        Assert.Equal(0x4007u, actual.Method);
    }

    [Fact]
    public void Parse_ReadsRawRequest()
    {
        // Длина 9; 0x81: протокол 1 с битом запроса; вызов 2; метод 3; тела нет.
        var actual = Parse(
            TestSupport.Bytes(
                0x09, 0x00, 0x00, 0x00,
                0x81,
                0x02, 0x00, 0x00, 0x00,
                0x03, 0x00, 0x00, 0x00)).Message!;

        Assert.Equal(RmcMode.Request, actual.Mode);
        Assert.Equal(1, actual.Protocol);
        Assert.Equal(2u, actual.CallId);
        Assert.Equal(3u, actual.Method);
        Assert.Equal(0, actual.Body.Length);
    }

    [Fact]
    public void Parse_SetsSettings()
    {
        var message = RmcMessage.CreateRequest(TestSupport.SwitchSettings, TestProtocol, 1, 1, ReadOnlyMemory<byte>.Empty);

        var actual = RoundTrip(message).Message!;

        Assert.Same(TestSupport.SwitchSettings, actual.Settings);
    }
}
