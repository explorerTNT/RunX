namespace RunX.Npln.Domain;

/// <summary>Промежуток [Start; End): окно расписания, смена кооператива или сезон.</summary>
public readonly record struct RotationWindow(DateTimeOffset Start, DateTimeOffset End)
{
    /// <summary>Длина промежутка.</summary>
    public TimeSpan Length => End - Start;

    /// <summary>Конец позже начала.</summary>
    public bool IsOrdered => End > Start;

    /// <summary>Момент внутри промежутка: не раньше начала и раньше конца.</summary>
    public bool Covers(DateTimeOffset at) => Start <= at && at < End;

    /// <summary>Промежутки пересекаются.</summary>
    public bool Overlaps(RotationWindow other) => Start < other.End && other.Start < End;

    /// <summary>Время начала в виде YYYYMMDDhhmmss: так игра пишет идентификатор смены кооператива.</summary>
    public string Stamp => Start.ToUniversalTime().ToString("yyyyMMddHHmmss", System.Globalization.CultureInfo.InvariantCulture);
}
