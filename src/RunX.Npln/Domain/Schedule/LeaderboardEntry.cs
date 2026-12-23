namespace RunX.Npln.Domain;

/// <summary>Результат игрока в таблице лидеров: лучший его результат и времена первого и лучшего результата.</summary>
public sealed record LeaderboardEntry(string UserName, long Score, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
