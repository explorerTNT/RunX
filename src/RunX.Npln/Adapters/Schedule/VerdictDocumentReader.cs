using Nn.Npln.Common;
using RunX.Npln.Domain;

namespace RunX.Npln.Adapters;

/// <summary>
/// Читает решение судьи матча (итоговый вердикт с status 1, который консоли пишут в хранилище документов)
/// и превращает его в итог, который принимают таблицы лидеров и счётчики.
/// Игроки берутся из users, teams и player_info.
/// </summary>
public static class VerdictDocumentReader
{
    private const int MaxPlayerName = 128;

    /// <summary>Читает итог из полей вердикта судьи; null, если документ или идентификатор запроса отсутствует.</summary>
    public static RecordedVerdict? Read(string? requestId, IReadOnlyDictionary<string, Value>? fields)
    {
        if (fields is null || string.IsNullOrWhiteSpace(requestId))
        {
            return null;
        }

        var players = new List<string>();
        AddNamed(players, fields, "users");
        AddNamed(players, fields, "teams");
        AddNamed(players, fields, "player_info");
        return new RecordedVerdict(requestId.Trim(), players.ToArray())
        {
            GoldenEggs = ReadLong(fields, "golden_ikura_num"),
            CoopMode = ReadText(fields, "coop_mode"),
            ShiftId = ReadText(fields, "shift_id"),
            LeaguePartId = ReadText(fields, "league_part_id"),
            TeamScore = ReadLong(fields, "est_mmr_team1"),
        };
    }

    /// <summary>То же для документа целиком.</summary>
    public static RecordedVerdict? Read(string? requestId, MapValue? document) => Read(requestId, document?.Fields);

    private static void AddNamed(List<string> players, IReadOnlyDictionary<string, Value> fields, string key)
    {
        if (!fields.TryGetValue(key, out var value))
        {
            return;
        }

        if (value.MapValue is { } map)
        {
            foreach (var team in map.Fields.Values)
            {
                AddArray(players, team);
            }
        }
        else
        {
            AddArray(players, value);
        }
    }

    private static void AddArray(List<string> players, Value value)
    {
        if (value.ArrayValue is not { } array)
        {
            return;
        }

        foreach (var item in array.Values)
        {
            if (item.MapValue is { } map && map.Fields.TryGetValue("npln_user_id", out var id))
            {
                AddPlayer(players, id.StringValue);
            }
            else
            {
                AddPlayer(players, item.StringValue);
            }
        }
    }

    private static void AddPlayer(List<string> players, string? name)
    {
        var player = (name ?? string.Empty).Trim();
        if (player.Length <= MaxPlayerName && ScheduleResourceNames.IsSegment(player) && !players.Contains(player))
        {
            players.Add(player);
        }
    }

    private static long ReadLong(IReadOnlyDictionary<string, Value> fields, string key) =>
        fields.TryGetValue(key, out var value) && value.ValueTypeCase == Value.ValueTypeOneofCase.IntegerValue ? value.IntegerValue : 0;

    private static string ReadText(IReadOnlyDictionary<string, Value> fields, string key) =>
        fields.TryGetValue(key, out var value) && value.ValueTypeCase == Value.ValueTypeOneofCase.StringValue ? value.StringValue.Trim() : string.Empty;
}
