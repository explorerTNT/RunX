namespace RunX.Npln.Domain;

/// <summary>
/// Расписание-заполнитель на время между фестивалями. Игра проверяет isFestOpened() как «сейчас позже открытия»:
/// пока открытие в будущем, ключ, результат и запись команды не запрашиваются, состояние фестиваля остаётся
/// «нет фестиваля» (1), и большой экран холла показывается. Пустой ответ оставил бы состояние недопустимым.
/// </summary>
public static class IdleFestTimetable
{
    /// <summary>Идентификатор фестиваля-заполнителя: первая буква J проходит проверку региона фестиваля.</summary>
    public const string FestId = "JUEA-00000";

    /// <summary>Регионы, в которых игра посылает расписание фестиваля.</summary>
    public static readonly IReadOnlyList<string> Regions = new[] { "JP", "US", "EU", "AP" };

    /// <summary>Расписание, открытие которого на год позже момента now, все пять моментов строго возрастают.</summary>
    public static FestTimes StartingAfter(DateTimeOffset now)
    {
        var open = new DateTimeOffset(now.ToUniversalTime().Date, TimeSpan.Zero).AddYears(1);
        var start = open.AddDays(7);
        var mid = start.AddDays(1);
        var end = mid.AddDays(1);
        return new FestTimes(open, start, mid, end, end.AddHours(2));
    }
}
