using RunX.Identity.Ports;

namespace RunX.UnitTests.Support.Identity;

/// <summary>
/// Управляемые часы: время задаётся и сдвигается вручную, чтобы проверять сроки сессий
/// и интервал обновления активности.
/// </summary>
internal sealed class ManualIdentityClock : IIdentityClock
{
    /// <summary>Начальное время: синтетическая дата, к реальным событиям не привязана.</summary>
    public static readonly DateTimeOffset Start = new(2031, 2, 3, 4, 5, 6, TimeSpan.Zero);

    /// <inheritdoc />
    public DateTimeOffset UtcNow { get; set; } = Start;

    /// <summary>Сдвигает время вперёд или назад на <paramref name="delta"/>.</summary>
    public void Advance(TimeSpan delta) => UtcNow += delta;
}
