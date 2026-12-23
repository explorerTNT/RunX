namespace RunX.Npln.Domain;

/// <summary>Строка таблицы с местом: место в списке и место с учётом равных результатов.</summary>
public sealed record RankedEntry(LeaderboardEntry Entry, int Rank, int TiedRank);
