namespace RunX.Npln.Domain;

/// <summary>
/// Ротация целиком: все виды расписания как один набор на общей временной базе. Игра читает их как одно целое:
/// устаревший набор она отвергает с видимой ошибкой, а набор, виды которого расходятся о настоящем моменте, роняет консоль.
/// Поэтому набор заменяется только целиком и не меняется после построения.
/// </summary>
public sealed record Rotation(
    string SetId,
    DateTimeOffset BuiltAt,
    IReadOnlyList<VsRotationSlot> Vs,
    IReadOnlyList<CoopRotationShift> Coop,
    IReadOnlyList<SeasonRotationWindow> Seasons,
    IReadOnlyList<LeagueRotationEvent> League)
{
    /// <summary>Момент, с которого ротация перестаёт описывать настоящее: конец последнего слота или последней смены.</summary>
    public DateTimeOffset ValidUntil
    {
        get
        {
            var until = Vs.Count > 0 ? Vs[^1].Window.End : DateTimeOffset.MaxValue;
            if (Coop.Count > 0 && Coop[^1].Window.End < until)
            {
                until = Coop[^1].Window.End;
            }

            return until;
        }
    }

    /// <summary>Слот versus, который покрывает момент, или null.</summary>
    public VsRotationSlot? VsSlotAt(DateTimeOffset at) => Vs.FirstOrDefault(slot => slot.Window.Covers(at));

    /// <summary>
    /// Слоты versus, начиная со слота перед тем, в котором находится момент: список игры начинается слотом раньше настоящего.
    /// Возвращается не более max слотов.
    /// </summary>
    public IReadOnlyList<VsRotationSlot> VsSlotsFrom(DateTimeOffset at, int max)
    {
        var index = 0;
        while (index < Vs.Count && Vs[index].Window.End <= at)
        {
            index++;
        }

        return Vs.Skip(Math.Max(0, index - 1)).Take(max).ToArray();
    }

    /// <summary>Смена кооператива, которая покрывает момент, или null.</summary>
    public CoopRotationShift? CoopShiftAt(DateTimeOffset at) => Coop.FirstOrDefault(shift => shift.Window.Covers(at));

    /// <summary>Смены кооператива, пересекающие промежуток [at; at + ahead), не более max.</summary>
    public IReadOnlyList<CoopRotationShift> CoopShiftsFrom(DateTimeOffset at, TimeSpan ahead, int max) =>
        Coop.Where(shift => shift.Window.End > at && shift.Window.Start < at + ahead).Take(max).ToArray();

    /// <summary>Сезон, который покрывает момент, или null.</summary>
    public SeasonRotationWindow? SeasonAt(DateTimeOffset at) => Seasons.FirstOrDefault(season => season.Window.Covers(at));

    /// <summary>Вызовы (League), которые ещё не закончились, не более max.</summary>
    public IReadOnlyList<LeagueRotationEvent> LeagueEventsAfter(DateTimeOffset at, int max) =>
        League.Where(entry => entry.Window.End > at).Take(max).ToArray();
}
