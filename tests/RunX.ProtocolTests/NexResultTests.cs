using RunX.Protocol.Domain;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки кода результата NEX: старший бит помечает ошибку.
/// </summary>
public class NexResultTests
{
    [Fact]
    public void ErrorMask_IsHighBit()
    {
        // Бит ошибки: старший бит 32-битного кода.
        Assert.Equal(0x80000000u, NexResult.ErrorMask);
    }

    [Fact]
    public void SuccessResult_ClearsErrorBit()
    {
        var result = NexResult.SuccessResult(0x80010002);

        // 0x80010002 & ~0x80000000 = 0x00010002.
        Assert.Equal(0x00010002u, result.Code);
        Assert.True(result.IsSuccess);
        Assert.False(result.IsError);
    }

    [Fact]
    public void SuccessResult_KeepsCodeWithoutErrorBit()
    {
        var result = NexResult.SuccessResult(0x00010002);

        Assert.Equal(0x00010002u, result.Code);
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void ErrorResult_SetsErrorBit()
    {
        var result = NexResult.ErrorResult(0x00010002);

        // 0x00010002 | 0x80000000 = 0x80010002.
        Assert.Equal(0x80010002u, result.Code);
        Assert.True(result.IsError);
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void ErrorResult_KeepsErrorBit()
    {
        var result = NexResult.ErrorResult(0x80010002);

        Assert.Equal(0x80010002u, result.Code);
        Assert.True(result.IsError);
    }
}
