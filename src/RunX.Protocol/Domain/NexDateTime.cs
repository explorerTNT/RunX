namespace RunX.Protocol.Domain;

/// <summary>
/// Отметка времени NEX, упакованная в битовое поле u64.
/// </summary>
/// <param name="Value">Сырое упакованное значение.</param>
/// <remarks>
/// Раскладка битов, от младших к старшим: секунды (6 бит), минуты (6 бит), часы (5 бит),
/// день (5 бит), месяц (4 бита), год (все оставшиеся 38 бит).
/// </remarks>
public readonly record struct NexDateTime(ulong Value)
{
    /// <summary>Секунды.</summary>
    public int Second => (int)(Value & 63);

    /// <summary>Минуты.</summary>
    public int Minute => (int)((Value >> 6) & 63);

    /// <summary>Часы.</summary>
    public int Hour => (int)((Value >> 12) & 31);

    /// <summary>День.</summary>
    public int Day => (int)((Value >> 17) & 31);

    /// <summary>Месяц.</summary>
    public int Month => (int)((Value >> 22) & 15);

    /// <summary>Год. Занимает 38 бит, поэтому не помещается в 32-битное целое без потери.</summary>
    public long Year => (long)(Value >> 26);

    /// <summary>Упаковывает календарные дату и время в отметку времени NEX.</summary>
    /// <remarks>
    /// Поля не проверяются и не усекаются: лишние биты переходят в соседние поля,
    /// а отрицательные значения расширяются знаком. Год задан как long, потому что
    /// в отметке времени под него отведено 38 бит.
    /// </remarks>
    public static NexDateTime FromCalendar(long year, int month, int day, int hour, int minute, int second)
    {
        unchecked
        {
            var bits = (ulong)second;
            bits |= (ulong)minute << 6;
            bits |= (ulong)hour << 12;
            bits |= (ulong)day << 17;
            bits |= (ulong)month << 22;
            bits |= (ulong)year << 26;
            return new NexDateTime(bits);
        }
    }

    /// <summary>Возвращает текущее время UTC как отметку времени NEX.</summary>
    public static NexDateTime UtcNow()
    {
        var now = DateTime.UtcNow;
        return FromCalendar(now.Year, now.Month, now.Day, now.Hour, now.Minute, now.Second);
    }

    /// <summary>Создаёт отметку из календарного времени с точностью до секунды.</summary>
    public static NexDateTime FromUniversalTime(DateTimeOffset value)
    {
        var utc = value.UtcDateTime;
        return FromCalendar(utc.Year, utc.Month, utc.Day, utc.Hour, utc.Minute, utc.Second);
    }

    /// <summary>
    /// Возвращает отметку как время UTC с точностью до секунды. false, если поля задают
    /// несуществующую дату, например месяц 15 или год за пределами календаря.
    /// </summary>
    public bool TryToUniversalTime(out DateTimeOffset value)
    {
        if (Year is < 1 or > 9999)
        {
            value = default;
            return false;
        }

        try
        {
            value = new DateTimeOffset((int)Year, Month, Day, Hour, Minute, Second, TimeSpan.Zero);
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            value = default;
            return false;
        }
    }
}
