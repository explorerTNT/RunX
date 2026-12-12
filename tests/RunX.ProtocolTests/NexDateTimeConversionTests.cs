using RunX.Protocol.Domain;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки перевода отметки времени NEX в календарное время и обратно: он нужен для срока
/// действия билетов.
/// </summary>
public class NexDateTimeConversionTests
{
    private static readonly DateTimeOffset Sample = new(2031, 1, 2, 3, 4, 5, TimeSpan.Zero);

    [Fact]
    public void FromUniversalTime_ThenTryToUniversalTime_RoundTrips()
    {
        var stamp = NexDateTime.FromUniversalTime(Sample);

        Assert.True(stamp.TryToUniversalTime(out var utc));
        Assert.Equal(Sample, utc);
        Assert.Equal(NexDateTime.FromCalendar(2031, 1, 2, 3, 4, 5), stamp);
    }

    [Fact]
    public void FromUniversalTime_TruncatesFractionAndUsesUtc()
    {
        // Доли секунды отбрасываются, а смещение зоны приводится к UTC.
        var withOffset = new DateTimeOffset(2031, 1, 2, 5, 4, 5, TimeSpan.FromHours(2)).AddMilliseconds(987);

        var stamp = NexDateTime.FromUniversalTime(withOffset);

        Assert.True(stamp.TryToUniversalTime(out var utc));
        Assert.Equal(new DateTimeOffset(2031, 1, 2, 3, 4, 5, TimeSpan.Zero), utc);
    }

    [Fact]
    public void TryToUniversalTime_ImpossibleDate_ReturnsFalse()
    {
        // Месяц 15 и тридцатое февраля существуют в битах отметки, но не в календаре.
        Assert.False(NexDateTime.FromCalendar(2031, 15, 2, 3, 4, 5).TryToUniversalTime(out _));
        Assert.False(NexDateTime.FromCalendar(2031, 2, 30, 0, 0, 0).TryToUniversalTime(out _));
        Assert.False(NexDateTime.FromCalendar(0, 1, 1, 0, 0, 0).TryToUniversalTime(out _));
    }
}
