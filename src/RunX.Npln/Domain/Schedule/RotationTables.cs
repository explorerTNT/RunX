namespace RunX.Npln.Domain;

/// <summary>
/// Идентификаторы игровых таблиц, по которым игра проверяет расписание (журнал фактов: таблицы VersusSceneInfo,
/// CoopSceneInfo, SeasonInfo и GearInfo). Это данные игры, а не записи настоящего сервера.
/// </summary>
public static class RotationTables
{
    /// <summary>Игра хранит не более 12 расписаний versus.</summary>
    public const int MaxVsSchedules = 12;

    /// <summary>Игра требует не менее 5 расписаний versus.</summary>
    public const int MinVsSchedules = 5;

    /// <summary>Стадии versus: идентификаторы от 1 до 26.</summary>
    public const int VsStageCount = 26;

    /// <summary>Стадии обычного кооператива.</summary>
    public static readonly IReadOnlyList<int> CoopStages = new[] { 1, 2, 4, 6, 7, 8, 9 };

    /// <summary>Босс обычной смены: имя, которое игра находит в своей таблице боссов.</summary>
    public const string CoopBoss = "SakelienGiant";

    /// <summary>Случайное оружие.</summary>
    public const int RandomWeapon = -1;

    /// <summary>Награда смены и существующие в таблице игры идентификаторы снаряжения каждого типа.</summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlyList<int>> CoopRewards = new Dictionary<string, IReadOnlyList<int>>(StringComparer.Ordinal)
    {
        ["Head"] = Join(21000, 21005, 21007, 21023),
        ["Clothes"] = Join(21000, 21006, 21008, 21017),
        ["Shoes"] = Enumerable.Range(21001, 9).ToArray(),
    };

    /// <summary>Строк в таблице сезонов игры: идентификаторы от 0 до 9.</summary>
    public const int SeasonsCount = 10;

    public static bool IsVsStage(int id) => id >= 1 && id <= VsStageCount;

    public static bool IsCoopStage(int id) => CoopStages.Contains(id);

    /// <summary>Сезоны в таблице игры: от 0 до 9.</summary>
    public static bool IsSeason(int id) => id >= 0 && id < SeasonsCount;

    /// <summary>Награда называет тип Head, Clothes или Shoes и снаряжение этого типа из таблицы игры.</summary>
    public static bool IsCoopReward(string? type, int gearId) =>
        type is not null && CoopRewards.TryGetValue(type, out var gear) && gear.Contains(gearId);

    /// <summary>Снаряжение типа type по номеру, по кругу.</summary>
    public static int CoopRewardAt(string type, int number)
    {
        var gear = CoopRewards[type];
        return gear[((number % gear.Count) + gear.Count) % gear.Count];
    }

    private static int[] Join(params int[] bounds) =>
        Enumerable.Range(0, bounds.Length / 2).SelectMany(i => Enumerable.Range(bounds[2 * i], bounds[2 * i + 1] - bounds[2 * i] + 1)).ToArray();
}
