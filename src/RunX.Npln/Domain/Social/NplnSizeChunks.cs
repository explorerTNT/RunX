namespace RunX.Npln.Domain;

/// <summary>
/// Деление списка по бюджету байт на одно сообщение потока. Весь список одним сообщением измеренно
/// обрывает разборщик игры, а сообщения потока клиент накапливает, поэтому деление безопасно.
/// Элемент, который сам больше бюджета, уходит отдельно, а не теряется: пропавший друг хуже большого сообщения.
/// </summary>
public static class NplnSizeChunks
{
    /// <summary>Делит элементы так, чтобы сумма размеров части не превышала бюджет, кроме случая одной части из одного элемента.</summary>
    public static IReadOnlyList<IReadOnlyList<T>> Split<T>(IReadOnlyList<T> items, Func<T, int> sizeOf, int budget)
    {
        var chunks = new List<IReadOnlyList<T>>();
        var current = new List<T>();
        var size = 0;
        foreach (var item in items)
        {
            var itemSize = sizeOf(item);
            if (current.Count > 0 && size + itemSize > budget)
            {
                chunks.Add(current);
                current = [];
                size = 0;
            }

            current.Add(item);
            size += itemSize;
        }

        if (current.Count > 0)
        {
            chunks.Add(current);
        }

        return chunks;
    }
}
