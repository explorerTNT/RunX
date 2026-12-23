namespace RunX.Npln.Domain.Content;

/// <summary>Тег отряда для испытаний: состав игроков, расписание и правило, на которых он построен.</summary>
public sealed record NplnLeagueTag(string Id, string Name, IReadOnlyList<string> Users, string LeagueSchedule, int GameRule, DateTimeOffset Created);
