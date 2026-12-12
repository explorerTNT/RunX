using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки разбора RMC на неверном вводе: несовпадение длины и обрыв полей.
/// Декодер не выбрасывает исключений: ошибка возвращается в результате.
/// </summary>
public class RmcParseErrorTests
{
    private static RmcParseResult Parse(params byte[] data) =>
        TestSupport.Services.RmcDecoder.Parse(TestSupport.SwitchSettings, data);

    [Fact]
    public void Parse_SizeInHeaderGreaterThanActual_ReturnsErrorWithoutMessage()
    {
        // Длина в заголовке 12, фактически за префиксом 2 байта.
        var result = Parse(0x0C, 0x00, 0x00, 0x00, 0x11, 0x00);

        Assert.Null(result.Message);
        Assert.IsType<InvalidDataException>(result.Error);
    }

    [Fact]
    public void Parse_SizeInHeaderLessThanActual_ReturnsErrorWithoutMessage()
    {
        // Длина в заголовке 0, фактически за префиксом 2 байта.
        var result = Parse(0x00, 0x00, 0x00, 0x00, 0x11, 0x00);

        Assert.Null(result.Message);
        Assert.IsType<InvalidDataException>(result.Error);
    }

    [Fact]
    public void Parse_SizeInHeaderIsUInt32Max_ReturnsErrorWithoutMessage()
    {
        // Длина в заголовке 0xFFFFFFFF не может совпасть с реальным размером.
        var result = Parse(0xFF, 0xFF, 0xFF, 0xFF, 0x11, 0x00);

        Assert.Null(result.Message);
        Assert.IsType<InvalidDataException>(result.Error);
    }

    [Fact]
    public void Parse_TruncatedLengthPrefix_ReturnsErrorWithoutMessage()
    {
        // От префикса длины остались 3 байта из 4.
        var result = Parse(0x02, 0x00, 0x00);

        Assert.Null(result.Message);
        Assert.IsType<InvalidDataException>(result.Error);
    }

    [Fact]
    public void Parse_EmptyData_ReturnsErrorWithoutMessage()
    {
        var result = Parse();

        Assert.Null(result.Message);
        Assert.IsType<InvalidDataException>(result.Error);
    }

    [Fact]
    public void Parse_TruncatedFields_ReturnsPartialMessageWithError()
    {
        // Длина 3 совпадает с фактической, но после байта протокола 0x80 от номера вызова осталось 2 байта.
        var result = Parse(0x03, 0x00, 0x00, 0x00, 0x80, 0x01, 0x02);

        // Сообщение возвращается частично заполненным, сначала проверяется ошибка.
        Assert.NotNull(result.Message);
        Assert.Equal(RmcMode.Request, result.Message!.Mode);
        Assert.Equal(0u, result.Message.CallId);
        Assert.IsType<EndOfStreamException>(result.Error);
    }

    [Fact]
    public void Parse_TruncatedSuccess_ReturnsPartialMessageWithError()
    {
        // Длина 4 = 1 + 1 + 2: протокол 0x11, успех 0x01 и два байта номера вызова вместо четырёх.
        var result = Parse(0x04, 0x00, 0x00, 0x00, 0x11, 0x01, 0x09, 0x00);

        Assert.NotNull(result.Message);
        Assert.Equal(RmcMode.Response, result.Message!.Mode);
        Assert.False(result.Message.IsError);
        Assert.IsType<EndOfStreamException>(result.Error);
    }

    [Fact]
    public void Parse_TruncatedError_ReturnsPartialMessageWithError()
    {
        // Длина 2: протокол 0x11 и признак неуспеха 0x00, код результата и номер вызова отсутствуют.
        var result = Parse(0x02, 0x00, 0x00, 0x00, 0x11, 0x00);

        Assert.True(result.Message!.IsError);
        Assert.Equal(0u, result.Message.Result);
        Assert.IsType<EndOfStreamException>(result.Error);
    }

    [Fact]
    public void Parse_ZeroLength_ReturnsPartialMessageWithError()
    {
        // Префикс длины 0 совпадает с пустым телом: читать дальше нечего.
        var result = Parse(0x00, 0x00, 0x00, 0x00);

        Assert.NotNull(result.Message);
        Assert.Equal(RmcMode.Response, result.Message!.Mode);
        Assert.IsType<EndOfStreamException>(result.Error);
    }

    [Fact]
    public void Parse_NullSettings_Throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => TestSupport.Services.RmcDecoder.Parse(null!, ReadOnlyMemory<byte>.Empty));
    }
}
