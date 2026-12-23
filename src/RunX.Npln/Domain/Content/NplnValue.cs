namespace RunX.Npln.Domain.Content;

/// <summary>
/// Значение поля документа NPLN. Набор типов повторяет nn.npln.common.Value, и тип переживает запись
/// и чтение: игра аварийно завершается (2162-0001) на поле без типа, а float и double для неё разные типы.
/// Значения неизменяемы, поэтому хранилище отдаёт их вызывающим без копирования.
/// </summary>
public abstract record NplnValue
{
    private NplnValue()
    {
    }

    /// <summary>Пустое значение.</summary>
    public sealed record Null : NplnValue;

    /// <summary>Логическое значение.</summary>
    public sealed record Flag(bool Content) : NplnValue;

    /// <summary>Целое 64-битное значение.</summary>
    public sealed record Integer(long Content) : NplnValue;

    /// <summary>Вещественное значение одинарной точности.</summary>
    public sealed record Float(float Content) : NplnValue;

    /// <summary>Вещественное значение двойной точности.</summary>
    public sealed record Double(double Content) : NplnValue;

    /// <summary>Момент времени.</summary>
    public sealed record Moment(DateTimeOffset Content) : NplnValue;

    /// <summary>Строка.</summary>
    public sealed record Text(string Content) : NplnValue;

    /// <summary>Строка байт. Два экземпляра равны, когда совпадает содержимое.</summary>
    public sealed record Bytes(ReadOnlyMemory<byte> Content) : NplnValue
    {
        public bool Equals(Bytes? other) => other is not null && Content.Span.SequenceEqual(other.Content.Span);

        public override int GetHashCode()
        {
            var hash = new HashCode();
            hash.AddBytes(Content.Span);
            return hash.ToHashCode();
        }
    }

    /// <summary>Массив значений.</summary>
    public sealed record Array(IReadOnlyList<NplnValue> Items) : NplnValue;

    /// <summary>Словарь значений: поля документа или вложенная карта.</summary>
    public sealed record Map(IReadOnlyDictionary<string, NplnValue> Fields) : NplnValue;

    /// <summary>Ссылка на другой ресурс.</summary>
    public sealed record Reference(string Content) : NplnValue;
}
