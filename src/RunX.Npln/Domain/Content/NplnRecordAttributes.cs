namespace RunX.Npln.Domain.Content;

/// <summary>
/// Атрибуты записей игрока GameRecord. Игра разбирает только словарь attributes, и каждый его ключ
/// необязателен; значения по умолчанию нужны, чтобы после первого NOT_FOUND чтения атрибутов игра
/// получила готовый документ.
/// </summary>
public static class NplnRecordAttributes
{
    /// <summary>Сезон, который присваивается атрибутам, если запрос его не назвал.</summary>
    public const int DefaultSeason = 1;

    /// <summary>Ранг B-: в него сбрасывается ранг при сбросе сезона.</summary>
    public const int RankResetFloor = 3;

    private const double StartingRate = 1500;
    private const double StartingDeviation = 350;
    private const double StartingVolatility = 0.06;
    private const double StartingXPower = 2000;

    /// <summary>
    /// Начальные поля режимов противника. Игра присылает уже готовый рейтинг turf war и отдельные
    /// сообщения для каждого правила и рейтинга X; в словарь попадают только названные.
    /// </summary>
    public static NplnValue.Map Versus(VersusSeed seed, ISet<string> reassign)
    {
        var fields = new Dictionary<string, NplnValue>(StringComparer.Ordinal)
        {
            ["season_id"] = NplnContentValues.Number(seed.Season),
            ["udemae"] = NplnContentValues.Number(0),
            ["udemae_point"] = NplnContentValues.Number(0),
            ["best_udemae"] = NplnContentValues.Number(0),
            ["is_udemae_reset"] = NplnContentValues.Flag(false),
        };
        reassign.Add("season_id");
        if (seed.TurfWarRate is { } rate)
        {
            AddRating(fields, "tw", rate);
            reassign.Add("mmr_initialized_tw");
        }

        foreach (var rule in seed.RatedRules)
        {
            AddRating(fields, rule, StartingRate);
            reassign.Add("mmr_initialized_" + rule);
        }

        foreach (var rule in seed.XRatedRules)
        {
            AddXPower(fields, rule);
            reassign.Add("x_power_initialized_" + rule);
        }

        return new NplnValue.Map(fields);
    }

    public static NplnValue.Map Coop(CoopSeed seed, ISet<string> reassign)
    {
        if (seed.ShiftId is not null)
        {
            reassign.Add("shift_id");
        }

        if (seed.GradePoint is not null)
        {
            reassign.Add("total_grade_point");
        }

        return NplnContentValues.Fields(
            ("shift_id", NplnContentValues.Text(seed.ShiftId ?? string.Empty)),
            ("limited_shift_id", NplnContentValues.Text(string.Empty)),
            ("mm_disable_limit", NplnContentValues.Number(0)),
            ("total_grade_point", NplnContentValues.Number(seed.GradePoint ?? 0)),
            ("smell", NplnContentValues.Number(0)));
    }

    /// <summary>
    /// Дополняет хранимые атрибуты значениями по умолчанию. Существующие значения сохраняются, кроме
    /// полей reassign, которые запрос задаёт заново. Повторная инициализация не стирает прогресс,
    /// а при отсутствии изменений возвращает прежний словарь.
    /// </summary>
    public static (NplnValue.Map Fields, bool Changed) Fill(NplnValue.Map? stored, NplnValue.Map defaults, IReadOnlySet<string> reassign)
    {
        if (stored is null)
        {
            return (defaults, true);
        }

        var fields = new Dictionary<string, NplnValue>(defaults.Fields, StringComparer.Ordinal);
        foreach (var (key, value) in stored.Fields)
        {
            if (!reassign.Contains(key))
            {
                fields[key] = value;
            }
        }

        var result = new NplnValue.Map(fields);
        return NplnContentValues.Same(stored, result) ? (stored, false) : (result, true);
    }

    /// <summary>Сброс ранга: выше B- ранг падает до B-, ниже опускается на ступень. Возвращает новый ранг.</summary>
    public static (NplnValue.Map Fields, long Rank) ResetRank(NplnValue.Map stored, int season)
    {
        var current = stored.Get("udemae").AsInteger();
        var rank = current > RankResetFloor ? RankResetFloor : current > 0 ? current - 1 : current;
        return (stored
            .With("season_id", NplnContentValues.Number(season))
            .With("udemae", NplnContentValues.Number(rank))
            .With("udemae_point", NplnContentValues.Number(0))
            .With("is_udemae_reset", NplnContentValues.Flag(true)), rank);
    }

    private static void AddRating(Dictionary<string, NplnValue> fields, string rule, double rate)
    {
        fields["mmr_initialized_" + rule] = NplnContentValues.Flag(true);
        fields["mmr_rate_" + rule] = NplnContentValues.Real(rate);
        fields["mmr_rd_" + rule] = NplnContentValues.Real(StartingDeviation);
        fields["mmr_vol_" + rule] = NplnContentValues.Real(StartingVolatility);
    }

    private static void AddXPower(Dictionary<string, NplnValue> fields, string rule)
    {
        fields["x_power_initialized_" + rule] = NplnContentValues.Flag(true);
        fields["x_power_is_initial_" + rule] = NplnContentValues.Flag(true);
        fields["x_power_" + rule] = NplnContentValues.Real(StartingXPower);
        fields["x_power_rd_" + rule] = NplnContentValues.Real(StartingDeviation);
        fields["x_power_vol_" + rule] = NplnContentValues.Real(StartingVolatility);
        fields["x_power_status_" + rule] = NplnContentValues.Number(0);
        fields["x_mmr_rate_" + rule] = NplnContentValues.Real(StartingXPower);
        fields["x_mmr_rd_" + rule] = NplnContentValues.Real(StartingDeviation);
        fields["x_mmr_vol_" + rule] = NplnContentValues.Real(StartingVolatility);
        fields["battle_count_solo_x_" + rule] = NplnContentValues.Number(0);
        fields["battle_count_pair_x_" + rule] = NplnContentValues.Number(0);
        fields["total_count_solo_win_x_" + rule] = NplnContentValues.Number(0);
        fields["total_count_solo_lose_x_" + rule] = NplnContentValues.Number(0);
        fields["total_count_pair_win_x_" + rule] = NplnContentValues.Number(0);
        fields["total_count_pair_lose_x_" + rule] = NplnContentValues.Number(0);
        fields["pair_decay_rate_history_x_" + rule] = NplnContentValues.ArrayOf();
    }

    /// <summary>Что запрос InitializeAttributes назвал для режимов противника.</summary>
    public sealed record VersusSeed(int Season, double? TurfWarRate, IReadOnlyList<string> RatedRules, IReadOnlyList<string> XRatedRules);

    /// <summary>Что запрос InitializeAttributes назвал для Salmon Run.</summary>
    public sealed record CoopSeed(string? ShiftId, int? GradePoint);
}
