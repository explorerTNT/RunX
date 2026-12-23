using Nn.Npln.Common;

namespace RunX.Npln.Domain.Sessions;

/// <summary>
/// Конфигурации подбора Splatoon 3: вместимость комнаты и разделение очередей.
/// Вместимость снята с двоичной проверки v11.3.0 и v12.0.1 (журнал фактов): консоль сама
/// проверяет состав и отказывается начинать битву при неполном числе игроков.
/// </summary>
public static class NplnMatchmakingConfigs
{
    /// <summary>Атрибуты билета, по которым очередь делится на непересекающиеся пулы.</summary>
    private static readonly string[] QueueDiscriminators =
    [
        "match_hash", "x_rank_region", "fest_id", "tournament_id",
        "game_mode", "game_rule", "fest_region", "shift_id", "league_part_id",
    ];

    /// <summary>Вместимость комнаты по имени конфигурации. 0, если имя о ней не говорит.</summary>
    public static int CapacityOf(string? config)
    {
        var name = NplnNames.LastSegment(config ?? string.Empty);
        if (name.Length == 0)
        {
            return 0;
        }

        if (name == "regular_match_config"
            || name.StartsWith("bankara_match_", StringComparison.Ordinal)
            || name.StartsWith("x_match_", StringComparison.Ordinal)
            || name.StartsWith("fest_match_", StringComparison.Ordinal)
            || name.StartsWith("league_match_", StringComparison.Ordinal))
        {
            return 8;
        }

        if (name.StartsWith("coop_", StringComparison.Ordinal))
        {
            return 4;
        }

        if (name.Contains("private_match", StringComparison.Ordinal))
        {
            return 10;
        }

        if (name.StartsWith("join_room_2_", StringComparison.Ordinal))
        {
            return 2;
        }

        if (name.StartsWith("join_room_4_", StringComparison.Ordinal))
        {
            return 4;
        }

        if (name.StartsWith("join_room_8_", StringComparison.Ordinal))
        {
            return 8;
        }

        return name == "minigame_config" ? 2 : 0;
    }

    /// <summary>
    /// Комната, закрытая для посторонних по смыслу конфигурации: частная битва, сборная друзей
    /// и дружеский подбор. В открытый поиск она попадает, только если хост явно объявил её публичной.
    /// </summary>
    public static bool IsInvitationOnly(string? config)
    {
        var name = NplnNames.LastSegment(config ?? string.Empty);
        return name.Contains("private", StringComparison.Ordinal)
            || name.StartsWith("join_room", StringComparison.Ordinal)
            || name.StartsWith("Friend", StringComparison.Ordinal);
    }

    /// <summary>Ключ пула: конфигурация и каждый дискриминатор, заданный в атрибутах первого участника.</summary>
    public static string PoolKey(string config, MapValue? attributes)
    {
        var parts = new List<string> { NplnNames.LastSegment(config) };
        foreach (var key in QueueDiscriminators)
        {
            var value = NplnValues.ScalarText(NplnValues.At(attributes, key));
            if (value.Length > 0)
            {
                parts.Add(key + "=" + value);
            }
        }

        return string.Join('\0', parts);
    }
}
