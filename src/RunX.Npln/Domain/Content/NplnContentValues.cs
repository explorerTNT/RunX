namespace RunX.Npln.Domain.Content;

/// <summary>Конструкторы значений документа и структурное сравнение.</summary>
public static class NplnContentValues
{
    /// <summary>Единственное пустое значение.</summary>
    public static readonly NplnValue Null = new NplnValue.Null();

    /// <summary>Словарь без полей: с него начинается любой новый документ.</summary>
    public static readonly NplnValue.Map NoFields = new(new Dictionary<string, NplnValue>(StringComparer.Ordinal));

    public static NplnValue Text(string text) => new NplnValue.Text(text);

    public static NplnValue Number(long number) => new NplnValue.Integer(number);

    public static NplnValue Real(double number) => new NplnValue.Double(number);

    public static NplnValue Flag(bool flag) => new NplnValue.Flag(flag);

    /// <summary>Массив; пустой массив тоже остаётся массивом, хранение само решает, что с ним делать.</summary>
    public static NplnValue ArrayOf(params NplnValue[] items) => new NplnValue.Array(items.ToArray());

    /// <summary>Словарь из перечисленных полей.</summary>
    public static NplnValue.Map Fields(params (string Key, NplnValue Value)[] fields)
    {
        var result = new Dictionary<string, NplnValue>(fields.Length, StringComparer.Ordinal);
        foreach (var (key, value) in fields)
        {
            result[key] = value;
        }

        return new NplnValue.Map(result);
    }

    /// <summary>Словарь с заменённым ключом. Исходный словарь не меняется.</summary>
    public static NplnValue.Map With(this NplnValue.Map map, string key, NplnValue value)
    {
        var fields = new Dictionary<string, NplnValue>(map.Fields, StringComparer.Ordinal)
        {
            [key] = value,
        };
        return new NplnValue.Map(fields);
    }

    /// <summary>Словарь без ключа. Исходный словарь не меняется.</summary>
    public static NplnValue.Map Without(this NplnValue.Map map, string key)
    {
        var fields = new Dictionary<string, NplnValue>(map.Fields, StringComparer.Ordinal);
        fields.Remove(key);
        return new NplnValue.Map(fields);
    }

    /// <summary>Словарь, если значение является словарём.</summary>
    public static NplnValue.Map? AsMap(this NplnValue? value) => value as NplnValue.Map;

    /// <summary>Целое значение; ноль, если значение другого типа или отсутствует.</summary>
    public static long AsInteger(this NplnValue? value) => value is NplnValue.Integer integer ? integer.Content : 0;

    /// <summary>Истина, только если значение является истиной.</summary>
    public static bool AsFlag(this NplnValue? value) => value is NplnValue.Flag flag && flag.Content;

    /// <summary>Строка; пустая строка, если значение другого типа или отсутствует.</summary>
    public static string AsText(this NplnValue? value) => value is NplnValue.Text text ? text.Content : string.Empty;

    /// <summary>Значение поля словаря или null, если поля или самого словаря нет.</summary>
    public static NplnValue? Get(this NplnValue.Map? map, string key) => map is not null && map.Fields.TryGetValue(key, out var value) ? value : null;

    /// <summary>
    /// Структурное равенство: массивы и словари равны по содержимому, моменты по времени,
    /// числа одинарной точности по битам (NaN равен NaN).
    /// </summary>
    public static bool Same(NplnValue? left, NplnValue? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null || left.GetType() != right.GetType())
        {
            return false;
        }

        return left switch
        {
            NplnValue.Array array => right is NplnValue.Array otherArray
                && array.Items.Count == otherArray.Items.Count
                && array.Items.Zip(otherArray.Items).All(pair => Same(pair.First, pair.Second)),
            NplnValue.Map map => right is NplnValue.Map otherMap && SameMaps(map, otherMap),
            NplnValue.Moment moment => right is NplnValue.Moment otherMoment && moment.Content.UtcTicks == otherMoment.Content.UtcTicks,
            NplnValue.Float single => right is NplnValue.Float otherSingle
                && BitConverter.SingleToInt32Bits(single.Content) == BitConverter.SingleToInt32Bits(otherSingle.Content),
            _ => left.Equals(right),
        };
    }

    private static bool SameMaps(NplnValue.Map left, NplnValue.Map right)
    {
        if (left.Fields.Count != right.Fields.Count)
        {
            return false;
        }

        foreach (var (key, value) in left.Fields)
        {
            if (!right.Fields.TryGetValue(key, out var other) || !Same(value, other))
            {
                return false;
            }
        }

        return true;
    }
}
