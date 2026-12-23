namespace RunX.Npln.Domain;

/// <summary>Счётчик сезона (например, сумма золотых икринок Big Run) и игроки, которые в него внесли вклад.</summary>
public sealed record CounterSeason(string Name, long Count, IReadOnlySet<string> Holders, DateTimeOffset StartTime, DateTimeOffset EndTime);
