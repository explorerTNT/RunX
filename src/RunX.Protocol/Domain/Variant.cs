namespace RunX.Protocol.Domain;

/// <summary>
/// Значение NEX Variant: полезная нагрузка с меткой типа. Метка задаётся всегда,
/// смысл имеет только то поле, которое соответствует <see cref="Type"/>.
/// </summary>
public readonly record struct Variant
{
    /// <summary>
    /// Создаёт значение с меткой Nil. Инициализаторы полей структуры выполняются только
    /// при вызове конструктора, поэтому конструктор объявлен явно.
    /// </summary>
    public Variant()
    {
    }

    /// <summary>Метка типа.</summary>
    public VariantType Type { get; init; }

    /// <summary>Целое со знаком (для <see cref="VariantType.Int64"/>).</summary>
    public long Int { get; init; }

    /// <summary>Число double (для <see cref="VariantType.Double"/>).</summary>
    public double Double { get; init; }

    /// <summary>Логическое значение (для <see cref="VariantType.Bool"/>).</summary>
    public bool Bool { get; init; }

    /// <summary>Строка (для <see cref="VariantType.String"/>).</summary>
    public string String { get; init; } = string.Empty;

    /// <summary>Отметка времени (для <see cref="VariantType.DateTime"/>).</summary>
    public NexDateTime Date { get; init; }

    /// <summary>Целое без знака (для <see cref="VariantType.Uint64"/>).</summary>
    public ulong Uint { get; init; }
}
