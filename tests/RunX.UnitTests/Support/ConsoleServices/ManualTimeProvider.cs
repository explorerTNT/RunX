namespace RunX.UnitTests.Support.ConsoleServices;

/// <summary>
/// Управляемые часы: время задаётся и сдвигается вручную, чтобы проверять срок вызова
/// и время в токенах.
/// </summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    /// <summary>Начальное время: синтетическая дата, к реальным событиям не привязана.</summary>
    public static readonly DateTimeOffset Start = new(2031, 3, 4, 5, 6, 7, TimeSpan.Zero);

    /// <summary>Текущее время UTC.</summary>
    public DateTimeOffset UtcNow { get; set; } = Start;

    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow() => UtcNow;

    /// <summary>Сдвигает время вперёд или назад на <paramref name="delta"/>.</summary>
    public void Advance(TimeSpan delta) => UtcNow += delta;
}
