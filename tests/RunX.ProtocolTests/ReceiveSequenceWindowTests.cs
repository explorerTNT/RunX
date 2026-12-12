using RunX.Protocol.Domain;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки окна принятых номеров: повторы не проходят, окно сдвигается и переживает
/// заворот счётчика.
/// </summary>
public class ReceiveSequenceWindowTests
{
    [Fact]
    public void Contains_EmptyWindow_IsFalse()
    {
        var window = new ReceiveSequenceWindow();

        Assert.False(window.Contains(1));
    }

    [Fact]
    public void TryMark_FirstNumber_IsNew()
    {
        var window = new ReceiveSequenceWindow();

        Assert.True(window.TryMark(1));
        Assert.True(window.Contains(1));
    }

    [Fact]
    public void TryMark_SameNumberAgain_IsOld()
    {
        var window = new ReceiveSequenceWindow();
        window.TryMark(7);

        Assert.False(window.TryMark(7));
    }

    [Fact]
    public void TryMark_NumberBehindNewestInsideWindow_IsOld()
    {
        var window = new ReceiveSequenceWindow();
        window.TryMark(100);
        window.TryMark(300);

        Assert.False(window.TryMark(100));
    }

    [Fact]
    public void TryMark_SkippedNumberBehindNewestInsideWindow_IsNew()
    {
        var window = new ReceiveSequenceWindow();
        window.TryMark(1);
        window.TryMark(200);

        // Номер, пропущенный раньше, принимается с опозданием, но только один раз.
        Assert.True(window.TryMark(150));
        Assert.False(window.TryMark(150));
    }

    [Fact]
    public void TryMark_SlidesWindowOverOldestNumbers()
    {
        var window = new ReceiveSequenceWindow();
        for (ushort sequence = 0; sequence < ReceiveSequenceWindow.Size; sequence++)
        {
            Assert.True(window.TryMark(sequence));
        }

        Assert.True(window.TryMark(ReceiveSequenceWindow.Size));

        // Номер 0 покинул окно и считается уже обработанным.
        Assert.False(window.TryMark(0));
        Assert.False(window.Contains(0));
    }

    [Fact]
    public void TryMark_NumberThatLeftWindow_IsOld()
    {
        var window = new ReceiveSequenceWindow();
        window.TryMark(5);

        Assert.True(window.TryMark(1000));
        Assert.False(window.TryMark(5));
        Assert.False(window.Contains(5));
    }

    [Fact]
    public void TryMark_SurvivesCounterWraparound()
    {
        var window = new ReceiveSequenceWindow();

        Assert.True(window.TryMark(65534));
        Assert.True(window.TryMark(65535));
        Assert.True(window.TryMark(0));
        Assert.True(window.TryMark(1));

        Assert.False(window.TryMark(65535));
        Assert.False(window.TryMark(1));
    }
}
