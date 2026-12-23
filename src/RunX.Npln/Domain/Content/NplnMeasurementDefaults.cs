namespace RunX.Npln.Domain.Content;

/// <summary>
/// Начальные поля измерений силы. Игра создаёт измерение один раз и затем меняет его сама,
/// поэтому поля по умолчанию нейтральны: рейтинг 1500, отклонение 350, волатильность 0.06.
/// </summary>
public static class NplnMeasurementDefaults
{
    private const double Rate = 1500;
    private const double Deviation = 350;
    private const double Volatility = 0.06;

    /// <summary>Испытания Anarchy Series.</summary>
    public static NplnValue.Map BankaraChallenge() => NplnContentValues.Fields(
        ("win_count", NplnContentValues.Number(0)),
        ("lose_count", NplnContentValues.Number(0)),
        ("state", NplnContentValues.Number(1)));

    public static NplnValue.Map FestPower() => NplnContentValues.Fields(
        ("fest_power_rate", NplnContentValues.Real(Rate)),
        ("fest_power_rd", NplnContentValues.Real(Deviation)),
        ("fest_power_vol", NplnContentValues.Real(Volatility)),
        ("fest_power_battle_num", NplnContentValues.Number(0)));

    public static NplnValue.Map BankaraPower() => NplnContentValues.Fields(
        ("bankara_power_rate", NplnContentValues.Real(Rate)),
        ("bankara_power_rd", NplnContentValues.Real(Deviation)),
        ("bankara_power_vol", NplnContentValues.Real(Volatility)),
        ("bankara_power_battle_num", NplnContentValues.Number(0)),
        ("bankara_power_is_initial", NplnContentValues.Flag(true)),
        ("bankara_power_status", NplnContentValues.Number(0)));

    public static NplnValue.Map LeaguePower() => NplnContentValues.Fields(
        ("league_power_rate", NplnContentValues.Real(Rate)),
        ("league_power_rd", NplnContentValues.Real(Deviation)),
        ("league_power_vol", NplnContentValues.Real(Volatility)),
        ("league_power_battle_num", NplnContentValues.Number(0)),
        ("league_power_is_initial", NplnContentValues.Flag(true)));

    public static NplnValue.Map WeaponPower(int weaponId) => NplnContentValues.Fields(
        ("weapon_id", NplnContentValues.Number(weaponId)),
        ("mmr_rate", NplnContentValues.Real(Rate)),
        ("mmr_rd", NplnContentValues.Real(Deviation)),
        ("mmr_vol", NplnContentValues.Real(Volatility)),
        ("battle_num", NplnContentValues.Number(0)),
        ("is_initial", NplnContentValues.Flag(true)),
        ("weapon_power", NplnContentValues.Real(Rate)),
        ("highest_power", NplnContentValues.Real(Rate)));
}
