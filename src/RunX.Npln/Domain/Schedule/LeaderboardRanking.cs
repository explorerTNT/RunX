namespace RunX.Npln.Domain;

/// <summary>Места, страницы и квантили таблицы лидеров.</summary>
public static class LeaderboardRanking
{
    /// <summary>Страница таблицы не длиннее ста строк.</summary>
    public const int MaxPage = 100;

    /// <summary>Проставляет места: равные результаты делят одно место, за ним идёт место по порядку списка.</summary>
    public static IReadOnlyList<RankedEntry> Rank(IReadOnlyList<LeaderboardEntry> ordered)
    {
        var ranked = new RankedEntry[ordered.Count];
        for (var i = 0; i < ordered.Count; i++)
        {
            var tied = i > 0 && ordered[i].Score == ordered[i - 1].Score ? ranked[i - 1].TiedRank : i + 1;
            ranked[i] = new RankedEntry(ordered[i], i + 1, tied);
        }

        return ranked;
    }

    /// <summary>
    /// Страница по условию запроса: строки со смещения offset, не более limit, а если назван игрок,
    /// то окно вокруг него. Отрицательное смещение означает, что названного игрока в таблице нет.
    /// </summary>
    public static (int Offset, int Count) Page(IReadOnlyList<LeaderboardEntry> ordered, int? limit, int? offset, string? aroundUser)
    {
        var size = limit is > 0 and < MaxPage ? limit.Value : MaxPage;
        int start;
        if (aroundUser is { Length: > 0 })
        {
            var index = 0;
            while (index < ordered.Count && ordered[index].UserName != aroundUser)
            {
                index++;
            }

            if (index == ordered.Count)
            {
                return (-1, 0);
            }

            start = Math.Max(0, index - size / 2);
        }
        else
        {
            start = offset is > 0 ? offset.Value : 0;
        }

        if (start >= ordered.Count)
        {
            return (start, 0);
        }

        return (start, Math.Min(size, ordered.Count - start));
    }

    /// <summary>Результат на квантили: доля 0.05 значит границу лучших 5 процентов.</summary>
    public static long ScoreAtQuantile(IReadOnlyList<LeaderboardEntry> ordered, double quantile)
    {
        if (ordered.Count == 0)
        {
            return 0;
        }

        var fraction = quantile > 1 ? quantile / 100 : quantile;
        if (!double.IsFinite(fraction) || fraction < 0)
        {
            fraction = 0;
        }

        if (fraction > 1)
        {
            fraction = 1;
        }

        return ordered[(int)Math.Floor(fraction * (ordered.Count - 1))].Score;
    }
}
