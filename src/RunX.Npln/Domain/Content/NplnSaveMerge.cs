namespace RunX.Npln.Domain.Content;

/// <summary>
/// Правила облачного сохранения, снятые с записей настоящего сервера: игра присылает частичное
/// save_data, словари сливаются рекурсивно, прочие значения заменяются, а пустой массив хранится
/// как пустое значение. Новые словари не меняют хранимые: хранилище может отдавать их другим вызывающим.
/// </summary>
public static class NplnSaveMerge
{
    /// <summary>Значение для хранения: пустой массив становится пустым значением на любой глубине.</summary>
    public static NplnValue Normalize(NplnValue value) => value switch
    {
        NplnValue.Array { Items.Count: 0 } => NplnContentValues.Null,
        NplnValue.Array array => new NplnValue.Array(array.Items.Select(Normalize).ToArray()),
        NplnValue.Map map => Merge(NplnContentValues.NoFields, map),
        _ => value,
    };

    /// <summary>
    /// Частичное сохранение поверх хранимого: поле-словарь сливается с хранимым словарём на каждой
    /// глубине, любое другое поле заменяет хранимое.
    /// </summary>
    public static NplnValue.Map Merge(NplnValue.Map stored, NplnValue.Map patch)
    {
        var fields = new Dictionary<string, NplnValue>(stored.Fields, StringComparer.Ordinal);
        foreach (var (key, value) in patch.Fields)
        {
            fields[key] = value is NplnValue.Map patchMap && stored.Fields.TryGetValue(key, out var current) && current is NplnValue.Map currentMap
                ? Merge(currentMap, patchMap)
                : Normalize(value);
        }

        return new NplnValue.Map(fields);
    }
}
