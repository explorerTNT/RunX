using RunX.Admin.Ports;

namespace RunX.AdminTests.Support;

/// <summary>
/// Управляемые часы: время задаётся тестом и сдвигается вручную, поэтому метки
/// аудита и времени изменения предсказуемы.
/// </summary>
internal sealed class FixedClock : IAdminClock
{
    /// <summary>Начальное календарное время: синтетическая дата, к реальным событиям не привязана.</summary>
    public static readonly DateTimeOffset StartUtcNow = new(2031, 1, 2, 3, 4, 5, TimeSpan.Zero);

    /// <inheritdoc />
    public DateTimeOffset UtcNow { get; set; } = StartUtcNow;

    /// <summary>Сдвигает время вперёд.</summary>
    public void Advance(TimeSpan delta) => UtcNow += delta;
}
