using Nn.Npln.Common;
using Nn.Npln.Gamesync.V1;

namespace RunX.Npln.Domain.Sessions;

/// <summary>
/// Судья матча Splatoon 3. Когда все готовы, каждая консоль пишет запрос @@RefereeRequest и следит
/// за коллекцией @@RefereeResult. Без вердикта отсчёт готовности заканчивается ошибкой связи.
/// Вердикт один: @@RefereeResult/{запрос}; status -1 (принято), затем 0 (старт) после записи
/// консолью @@Profile и 1 (итог) после отчёта @@RefereeReport. Порядок -1, 0, 1 игра проверяет.
/// </summary>
public static class NplnReferee
{
    private const long Accepted = -1;

    private const long Kickoff = 0;

    private const long Decided = 1;

    /// <summary>Поля, которые вердикт переносит из запроса и отчёта. Остальные поля игры не повторяются.</summary>
    private static readonly HashSet<string> VerdictFields = new(StringComparer.Ordinal)
    {
        "bankara_open_schedule_id", "boss_id", "color_pattern", "competition_type", "coop_mode", "danger_rate",
        "deemed_result", "est_mmr_team1", "est_mmr_team2", "est_mmr_team3", "event_detail", "event_parameter",
        "event_type", "event_type_id", "fest_id", "fest_match_type", "fest_region", "fest_resource_id", "game_mode",
        "game_rule", "golden_ikura_num", "ikura_num", "is_thanks", "job_id", "job_type", "job_type_string",
        "kuma_weapons", "league_part_id", "main_weapons", "mm_region", "mode", "parent_npln_user_id",
        "personal_result", "player_info", "request_id", "scenario", "scenario_code", "schedule_stage", "season_id",
        "seed", "shift_id", "shift_time", "smell_num", "stage", "status", "tag_id", "team_result", "teams",
        "tournament_id", "trace_id", "users", "version",
    };

    /// <summary>Обрабатывает записанный документ: запуск матча, вердикт начала или вердикт итога.</summary>
    public static void OnWritten(NplnSessionState state, NplnRoom room, string name, MapValue written)
    {
        if (room.Connections.Count == 0)
        {
            return;
        }

        if (NplnDocumentNames.IsKickoff(name))
        {
            KickOff(state, room);
            return;
        }

        if (NplnDocumentNames.VerdictId(name) is not { Length: > 0 } verdictId)
        {
            return;
        }

        var resultName = NplnDocumentNames.VerdictName(name, verdictId);
        var previous = room.Documents.GetValueOrDefault(resultName);
        var report = name.Contains(NplnDocumentNames.RefereeReport, StringComparison.Ordinal);
        if (report && previous is not null && NplnValues.NumberOf(previous, "status") == Decided)
        {
            return;
        }

        var verdict = Verdict(room, previous, written, report, verdictId);
        room.Documents[resultName] = verdict;
        state.Emit(NplnSessionEvent.Document(room.Id, resultName, DocumentChange.Types.DocumentChangeType.Updated, verdict));
        if (NplnValues.NumberOf(verdict, "status") == Decided)
        {
            state.Emit(new NplnSessionEvent(NplnSessionEvent.Kinds.MatchDecided, room.Id)
            {
                Result = new NplnMatchResult(room.Id, room.ConfigName, verdictId, verdict.Fields),
            });
        }
    }

    /// <summary>
    /// Состав команд, когда запрос его не называет: кооператив весь в team1, трёхцветная битва
    /// 2/4/2 (атакующие, защищающие, атакующие), обычная битва и частная по очереди team1 и team2
    /// в порядке прихода игроков.
    /// </summary>
    public static Value Teams(NplnRoom room, IReadOnlyDictionary<string, Value> context)
    {
        var players = room.Connections.Values
            .Where(connection => connection.UserName.Length > 0)
            .OrderBy(connection => connection.Rank)
            .Select(connection => NplnValues.Text(connection.UserName))
            .ToList();
        var coop = NplnValues.ScalarText(context.GetValueOrDefault("coop_mode")).Length > 0;
        var tricolor = room.ConfigName.Contains("tricolor", StringComparison.OrdinalIgnoreCase)
            || new[] { "game_mode", "mode", "game_rule", "event_type" }
                .Any(key => NplnValues.ScalarText(context.GetValueOrDefault(key)).Contains("tricolor", StringComparison.OrdinalIgnoreCase));
        var teams = new Dictionary<string, List<Value>>
        {
            ["team1"] = [],
            ["team2"] = [],
            ["team3"] = [],
        };
        for (var index = 0; index < players.Count; index++)
        {
            var team = coop
                ? "team1"
                : tricolor
                    ? index < 2 ? "team1" : index < 6 ? "team2" : "team3"
                    : index % 2 == 0 ? "team1" : "team2";
            teams[team].Add(players[index]);
        }

        return NplnValues.Map(teams.ToDictionary(pair => pair.Key, pair => NplnValues.List(pair.Value)));
    }

    /// <summary>Запись @@Profile переводит все принятые вердикты комнаты в старт.</summary>
    private static void KickOff(NplnSessionState state, NplnRoom room)
    {
        foreach (var name in room.Documents.Keys.Where(name => name.Contains(NplnDocumentNames.RefereeResult + "/", StringComparison.Ordinal)).ToArray())
        {
            if (NplnValues.NumberOf(room.Documents[name], "status") != Accepted)
            {
                continue;
            }

            var kicked = NplnValues.Merge(room.Documents[name], new MapValue { Fields = { ["status"] = NplnValues.Number(Kickoff) } });
            room.Documents[name] = kicked;
            state.Emit(NplnSessionEvent.Document(room.Id, name, DocumentChange.Types.DocumentChangeType.Updated, kicked));
        }
    }

    private static MapValue Verdict(NplnRoom room, MapValue? previous, MapValue written, bool report, string verdictId)
    {
        var fields = new Dictionary<string, Value>(StringComparer.Ordinal);
        if (previous is not null)
        {
            foreach (var (key, value) in previous.Fields.Where(pair => VerdictFields.Contains(pair.Key)))
            {
                fields[key] = value;
            }
        }

        foreach (var (key, value) in written.Fields)
        {
            if (VerdictFields.Contains(key))
            {
                fields[key] = value;
            }
        }

        fields["request_id"] = NplnValues.Text(verdictId);
        fields["trace_id"] = NplnValues.Text(room.Id.Replace("-", string.Empty, StringComparison.Ordinal));
        Ensure(fields, "season_id", NplnValues.Number(1));
        Ensure(fields, "fest_id", NplnValues.Text(string.Empty));
        Ensure(fields, "league_part_id", NplnValues.Text(string.Empty));
        Ensure(fields, "tournament_id", NplnValues.Text(string.Empty));
        if (!fields.TryGetValue("teams", out var teams))
        {
            fields["teams"] = teams = Teams(room, fields);
        }

        // Одна запись users на игрока: игра сверяет их количество с составом.
        if (!fields.ContainsKey("users"))
        {
            var users = new List<Value>();
            if (teams.MapValue is { } groups)
            {
                foreach (var team in new[] { "team1", "team2", "team3" })
                {
                    if (groups.Fields.TryGetValue(team, out var members) && members.ArrayValue is not null)
                    {
                        users.AddRange(members.ArrayValue.Values);
                    }
                }
            }

            fields["users"] = NplnValues.List(users);
        }

        fields["status"] = NplnValues.Number(report ? Decided : Accepted);
        return new MapValue { Fields = { fields } };
    }

    private static void Ensure(Dictionary<string, Value> fields, string key, Value value)
    {
        if (!fields.ContainsKey(key))
        {
            fields[key] = value;
        }
    }
}
