namespace RunX.Npln.Domain.Content;

/// <summary>
/// Доработка облачного сохранения при создании, чтении и записи. Четырёхзначный идентификатор игрока
/// присваивает сервер. Настройки стартового прогресса не понижают существующее сохранение:
/// они только дополняют его, поэтому их можно применять к каждому сохранению.
/// </summary>
public static class NplnSaveProgress
{
    private const string VersusLobby = "LobbyVersus";
    private const string WatchedFirstBattle = "IsWatchedAfterFirstBattle";
    private const string WatchedRankUnlock = "IsWatchedUnlockBankaraMatch";
    private const string Rank = "PlayerRank";
    private const string RankExperience = "PlayerRankExp";
    private const string WeaponLicenses = "WeaponLicense";
    private const string Identifier = "Identifier";

    /// <summary>Верхняя граница стартового уровня.</summary>
    public const int MaximumStarterLevel = 10;

    /// <summary>Уровень, с которого открываются ранговые битвы.</summary>
    public const int RankedUnlockLevel = 10;

    public static NplnValue.Map Apply(NplnValue.Map fields, bool unlockPrivateBattle, int starterLevel, string nameTag)
    {
        var result = WithIdentifier(fields, nameTag);
        if (unlockPrivateBattle)
        {
            result = WithLobbyFlag(result, WatchedFirstBattle);
        }

        // PlayerRank счёт от нуля: четвёртый уровень хранится как 3.
        var level = Math.Clamp(starterLevel, 1, MaximumStarterLevel);
        if (level > 1)
        {
            result = RaiseRank(result, level - 1);
        }

        return level >= RankedUnlockLevel ? WithLobbyFlag(result, WatchedRankUnlock) : result;
    }

    private static NplnValue.Map WithIdentifier(NplnValue.Map fields, string nameTag) =>
        fields.Get(Identifier) is NplnValue.Text { Content.Length: > 0 } ? fields : fields.With(Identifier, NplnContentValues.Text(nameTag));

    /// <summary>
    /// Флаг LobbyVersus. Без IsWatchedAfterFirstBattle новый игрок не попадает в частные битвы:
    /// игра открывает их только после первой открытой битвы.
    /// </summary>
    private static NplnValue.Map WithLobbyFlag(NplnValue.Map fields, string flag)
    {
        var lobby = fields.Get(VersusLobby).AsMap() ?? NplnContentValues.NoFields;
        return lobby.Get(flag).AsFlag() ? fields : fields.With(VersusLobby, lobby.With(flag, NplnContentValues.Flag(true)));
    }

    /// <summary>Поднимает уровень до целевого, обнуляет опыт уровня и прибавляет лицензии оружия: по одной за уровень.</summary>
    private static NplnValue.Map RaiseRank(NplnValue.Map fields, int targetRank)
    {
        var rank = fields.Get(Rank);
        // Чужой формат уровня не трогаем: сохранение не понижается и не переписывается вслепую.
        if (rank is not null and not (NplnValue.Null or NplnValue.Integer))
        {
            return fields;
        }

        var currentRank = rank.AsInteger();
        if (currentRank >= targetRank)
        {
            return fields;
        }

        return fields
            .With(Rank, NplnContentValues.Number(targetRank))
            .With(RankExperience, NplnContentValues.Number(0))
            .With(WeaponLicenses, NplnContentValues.Number(fields.Get(WeaponLicenses).AsInteger() + targetRank - currentRank));
    }
}
