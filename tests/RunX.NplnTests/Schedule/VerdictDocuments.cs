using Nn.Npln.Common;

namespace RunX.NplnTests.Schedule;

/// <summary>Решение судьи матча в том виде, в каком его пишут консоли.</summary>
public static class VerdictDocuments
{
    public const string BigRunShift = "20261220160000";

    /// <summary>Кооперативная смена: игроки, режим, смена и золотые икринки.</summary>
    public static MapValue Coop(string mode, string shiftId, long eggs, params string[] players)
    {
        var document = new MapValue
        {
            Fields =
            {
                ["status"] = new Value { IntegerValue = 1 },
                ["coop_mode"] = new Value { StringValue = mode },
                ["shift_id"] = new Value { StringValue = shiftId },
                ["golden_ikura_num"] = new Value { IntegerValue = eggs },
                ["teams"] = new Value { MapValue = new MapValue() },
            },
        };
        var teams = document.Fields["teams"].MapValue.Fields;
        teams["team1"] = new Value { ArrayValue = new ArrayValue() };
        var team = teams["team1"].ArrayValue.Values;
        foreach (var player in players)
        {
            team.Add(new Value { StringValue = player });
        }

        return document;
    }

    /// <summary>Событие Лиги: результат команды.</summary>
    public static MapValue League(string leaguePartId, long teamScore, params string[] players)
    {
        var document = new MapValue
        {
            Fields =
            {
                ["league_part_id"] = new Value { StringValue = leaguePartId },
                ["est_mmr_team1"] = new Value { IntegerValue = teamScore },
                ["users"] = new Value { ArrayValue = new ArrayValue() },
            },
        };
        var users = document.Fields["users"].ArrayValue.Values;
        foreach (var player in players)
        {
            users.Add(new Value { StringValue = player });
        }

        return document;
    }
}
