namespace RunX.Npln.Domain.Content;

/// <summary>
/// Порядок значений для фильтров и сортировки запросов: сначала по типу (пустое, логическое, число,
/// момент, строка, байты, ссылка, массив, словарь), затем по значению. Так значения упорядочивает
/// хранилище документов настоящих серверов, и игра строит свои запросы на этом порядке.
/// </summary>
public static class NplnValueOrder
{
    /// <summary>Ранг типа. У отсутствующего и пустого значения ранг ноль, поэтому они равны друг другу.</summary>
    public static int Rank(NplnValue? value) => value switch
    {
        null or NplnValue.Null => 0,
        NplnValue.Flag => 1,
        NplnValue.Integer or NplnValue.Float or NplnValue.Double => 2,
        NplnValue.Moment => 3,
        NplnValue.Text => 4,
        NplnValue.Bytes => 5,
        NplnValue.Reference => 6,
        NplnValue.Array => 7,
        NplnValue.Map => 8,
        _ => 9,
    };

    public static bool IsNumber(NplnValue? value) => Rank(value) == 2;

    public static bool IsNaN(NplnValue? value) => value switch
    {
        NplnValue.Float single => float.IsNaN(single.Content),
        NplnValue.Double wide => double.IsNaN(wide.Content),
        _ => false,
    };

    /// <summary>Числовое значение; ноль у значения другого типа. Целые теряют точность дальше 2 в 53 степени.</summary>
    public static double Numeric(NplnValue? value) => value switch
    {
        NplnValue.Integer integer => integer.Content,
        NplnValue.Float single => single.Content,
        NplnValue.Double wide => wide.Content,
        _ => 0,
    };

    /// <summary>Сравнение двух значений: меньше нуля, ноль или больше нуля.</summary>
    public static int Compare(NplnValue? left, NplnValue? right)
    {
        var leftRank = Rank(left);
        var rightRank = Rank(right);
        if (leftRank != rightRank)
        {
            return leftRank.CompareTo(rightRank);
        }

        return left switch
        {
            null or NplnValue.Null => 0,
            NplnValue.Flag flag => flag.Content.CompareTo(((NplnValue.Flag)right!).Content),
            NplnValue.Integer when right is NplnValue.Integer otherInteger => ((NplnValue.Integer)left).Content.CompareTo(otherInteger.Content),
            NplnValue.Integer or NplnValue.Float or NplnValue.Double => CompareReal(Numeric(left), Numeric(right)),
            NplnValue.Moment moment => moment.Content.UtcTicks.CompareTo(((NplnValue.Moment)right!).Content.UtcTicks),
            NplnValue.Text text => string.CompareOrdinal(text.Content, ((NplnValue.Text)right!).Content),
            NplnValue.Bytes bytes => bytes.Content.Span.SequenceCompareTo(((NplnValue.Bytes)right!).Content.Span),
            NplnValue.Reference reference => string.CompareOrdinal(reference.Content, ((NplnValue.Reference)right!).Content),
            NplnValue.Array array => CompareArrays(array, (NplnValue.Array)right!),
            NplnValue.Map map => CompareMaps(map, (NplnValue.Map)right!),
            _ => 0,
        };
    }

    /// <summary>Сравнение вещественных чисел: NaN меньше любого числа и равен другому NaN.</summary>
    public static int CompareReal(double left, double right)
    {
        var leftNaN = double.IsNaN(left);
        var rightNaN = double.IsNaN(right);
        if (leftNaN && rightNaN)
        {
            return 0;
        }

        if (leftNaN || left < right)
        {
            return -1;
        }

        return rightNaN || left > right ? 1 : 0;
    }

    private static int CompareArrays(NplnValue.Array left, NplnValue.Array right)
    {
        var shared = Math.Min(left.Items.Count, right.Items.Count);
        for (var index = 0; index < shared; index++)
        {
            var order = Compare(left.Items[index], right.Items[index]);
            if (order != 0)
            {
                return order;
            }
        }

        return left.Items.Count.CompareTo(right.Items.Count);
    }

    private static int CompareMaps(NplnValue.Map left, NplnValue.Map right)
    {
        var leftKeys = left.Fields.Keys.ToArray();
        var rightKeys = right.Fields.Keys.ToArray();
        Array.Sort(leftKeys, StringComparer.Ordinal);
        Array.Sort(rightKeys, StringComparer.Ordinal);
        var shared = Math.Min(leftKeys.Length, rightKeys.Length);
        for (var index = 0; index < shared; index++)
        {
            var order = string.CompareOrdinal(leftKeys[index], rightKeys[index]);
            if (order != 0)
            {
                return order;
            }

            order = Compare(left.Fields[leftKeys[index]], right.Fields[rightKeys[index]]);
            if (order != 0)
            {
                return order;
            }
        }

        return leftKeys.Length.CompareTo(rightKeys.Length);
    }
}
