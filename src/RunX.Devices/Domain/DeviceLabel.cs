using System.Text;

namespace RunX.Devices.Domain;

/// <summary>
/// Необязательная метка устройства: до 32 символов (считаются кодовые точки Юникода)
/// без управляющих символов. Метка только для показа владельцу, в поиске и сравнении
/// устройств не участвует. Не заданная метка считается пустой.
/// </summary>
public readonly struct DeviceLabel : IEquatable<DeviceLabel>
{
    /// <summary>Максимальная длина метки в символах.</summary>
    public const int MaxLength = 32;

    private readonly string? _value;

    private DeviceLabel(string value)
    {
        _value = value;
    }

    /// <summary>Метка в форме для показа или пустая строка, если метка не задана.</summary>
    public string Value => _value ?? string.Empty;

    /// <summary>true, если метка не задана (значение по умолчанию).</summary>
    public bool IsEmpty => _value is null;

    /// <summary>Создаёт метку из строки после проверки.</summary>
    /// <exception cref="FormatException">Строка не проходит правила метки.</exception>
    public static DeviceLabel Create(string? value)
    {
        if (!TryCreate(value, out var label))
        {
            throw new FormatException(
                $"Метка не прошла проверку: нужно не больше {MaxLength} символов без управляющих символов.");
        }

        return label;
    }

    /// <summary>
    /// Проверяет строку по правилам метки и создаёт метку. null и пустая строка дают пустую
    /// метку. Управляющие символы не обрезаются и не заменяются: такая метка отклоняется,
    /// иначе перевод строки или ESC из метки попали бы в журнал.
    /// </summary>
    public static bool TryCreate(string? value, out DeviceLabel label)
    {
        label = default;
        if (string.IsNullOrEmpty(value))
        {
            return true;
        }

        var length = 0;
        foreach (var rune in value.EnumerateRunes())
        {
            if (Rune.IsControl(rune))
            {
                return false;
            }

            length++;
            if (length > MaxLength)
            {
                return false;
            }
        }

        label = new DeviceLabel(value);
        return true;
    }

    /// <inheritdoc />
    public bool Equals(DeviceLabel other) =>
        string.Equals(Value, other.Value, StringComparison.Ordinal);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is DeviceLabel other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() =>
        string.GetHashCode(Value, StringComparison.Ordinal);

    /// <summary>Метки совпадают.</summary>
    public static bool operator ==(DeviceLabel left, DeviceLabel right) => left.Equals(right);

    /// <summary>Метки различаются.</summary>
    public static bool operator !=(DeviceLabel left, DeviceLabel right) => !left.Equals(right);

    /// <summary>Возвращает метку в форме для показа.</summary>
    public override string ToString() => Value;
}
