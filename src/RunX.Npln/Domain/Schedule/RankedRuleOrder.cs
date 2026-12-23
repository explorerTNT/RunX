namespace RunX.Npln.Domain;

/// <summary>
/// Правила четырёх ранговых режимов в слоте versus. Ранговые режимы никогда не играют в бой за территорию
/// (turf war, правило 0), и в одном слоте все четыре правила разные. Порядок выводится из времени начала слота,
/// поэтому продление ротации не меняет правила уже опубликованных слотов.
/// </summary>
public static class RankedRuleOrder
{
    /// <summary>Слот versus длится два часа.</summary>
    public static readonly TimeSpan SlotLength = TimeSpan.FromHours(2);

    private static readonly IReadOnlyList<IReadOnlyList<int>> Orders = Build();

    /// <summary>Правила лестниц слота в порядке Ranked: серия Анархии, открытая Анархия, X, Лига.</summary>
    public static IReadOnlyList<int> ForSlot(DateTimeOffset slotStart)
    {
        var index = slotStart.ToUnixTimeSeconds() / (long)SlotLength.TotalSeconds;
        if (index < 0)
        {
            index = -index;
        }

        return Orders[(int)(index % Orders.Count)];
    }

    /// <summary>Все 24 порядка четырёх правил: соседние слоты перебирают их по кругу.</summary>
    private static IReadOnlyList<IReadOnlyList<int>> Build()
    {
        var orders = new List<IReadOnlyList<int>>();
        var current = new List<int>(VsRotationSlot.RankedModeCount);
        var used = new bool[VsRotationSlot.RankedModeCount];
        Walk(current, used, orders);
        return orders;
    }

    private static void Walk(List<int> current, bool[] used, List<IReadOnlyList<int>> orders)
    {
        if (current.Count == VsRotationSlot.RankedModeCount)
        {
            orders.Add(current.ToArray());
            return;
        }

        for (var rule = 1; rule <= VsRotationSlot.RankedModeCount; rule++)
        {
            if (used[rule - 1])
            {
                continue;
            }

            used[rule - 1] = true;
            current.Add(rule);
            Walk(current, used, orders);
            current.RemoveAt(current.Count - 1);
            used[rule - 1] = false;
        }
    }
}
