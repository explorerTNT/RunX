namespace RunX.Devices.Domain;

/// <summary>
/// Случайный внутренний идентификатор устройства RunX. Выдаётся сервером генератором
/// случайных чисел и не связан с серийным номером консоли или другими идентификаторами,
/// пришедшими от консоли.
/// </summary>
public readonly record struct DeviceId(ulong Value)
{
    /// <summary>Нулевое значение: идентификатор не задан.</summary>
    public static DeviceId None => new(0);

    /// <summary>Возвращает true, если идентификатор не задан.</summary>
    public bool IsNone => Value == 0;

    /// <summary>Возвращает шестнадцатеричное представление идентификатора.</summary>
    public override string ToString() => Value.ToString("x16");
}
