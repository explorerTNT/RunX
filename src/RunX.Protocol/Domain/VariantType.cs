namespace RunX.Protocol.Domain;

/// <summary>
/// Метки типа значения <see cref="Variant"/>. Неизвестные значения сохраняются как есть.
/// </summary>
public enum VariantType : byte
{
    /// <summary>Пустое значение.</summary>
    Nil = 0,

    /// <summary>Целое со знаком s64.</summary>
    Int64 = 1,

    /// <summary>Число double.</summary>
    Double = 2,

    /// <summary>Логическое значение.</summary>
    Bool = 3,

    /// <summary>Строка.</summary>
    String = 4,

    /// <summary>Отметка времени.</summary>
    DateTime = 5,

    /// <summary>Целое без знака u64.</summary>
    Uint64 = 6,
}
