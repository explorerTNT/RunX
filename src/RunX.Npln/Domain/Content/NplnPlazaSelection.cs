namespace RunX.Npln.Domain.Content;

/// <summary>Порядок публикаций площади в ответе Locker и Canola и предел длины списка.</summary>
public static class NplnPlazaSelection
{
    /// <summary>
    /// Сначала публикации друзей, затем самые свежие по времени публикации, затем с большим числом
    /// голосов «Свежо!». При полном равенстве решает путь, чтобы порядок не зависел от хранения.
    /// </summary>
    public static IOrderedEnumerable<NplnPlazaEntry> Order(IEnumerable<NplnPlazaEntry> entries, IReadOnlySet<string> friends) =>
        entries.OrderByDescending(entry => friends.Contains(entry.Owner))
            .ThenByDescending(entry => entry.Updated)
            .ThenByDescending(entry => entry.Fresh)
            .ThenByDescending(entry => entry.Path, StringComparer.Ordinal);

    /// <summary>Сколько публикаций вернуть: предел по умолчанию или меньше, если params просит limit, count или max_count.</summary>
    public static int Limit(NplnValue.Map? parameters, int maximum)
    {
        var limit = maximum;
        foreach (var key in new[] { "limit", "count", "max_count" })
        {
            var requested = parameters.Get(key).AsInteger();
            if (requested > 0 && requested < limit)
            {
                limit = (int)requested;
            }
        }

        return limit;
    }

    /// <summary>Оставляет не более maximum записей, выбрасывая самые старые.</summary>
    public static IReadOnlyList<NplnPlazaEntry> Fit(IEnumerable<NplnPlazaEntry> entries, int maximum) =>
        entries.OrderByDescending(entry => entry.Updated).Take(maximum).ToArray();
}
