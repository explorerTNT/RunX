namespace RunX.Npln.Domain;

/// <summary>
/// Порядок таблицы: лучший результат выше; при равных результатах выше тот, кто достиг его раньше;
/// при полном равенстве порядок имён игрока однозначный.
/// </summary>
public sealed class LeaderboardOrder : IComparer<LeaderboardEntry>
{
    public static readonly LeaderboardOrder Instance = new();

    public int Compare(LeaderboardEntry? x, LeaderboardEntry? y)
    {
        if (x is null || y is null)
        {
            return ReferenceEquals(x, y) ? 0 : x is null ? -1 : 1;
        }

        if (x.Score != y.Score)
        {
            return y.Score.CompareTo(x.Score);
        }

        if (x.UpdatedAt != y.UpdatedAt)
        {
            return x.UpdatedAt.CompareTo(y.UpdatedAt);
        }

        return string.CompareOrdinal(x.UserName, y.UserName);
    }
}
