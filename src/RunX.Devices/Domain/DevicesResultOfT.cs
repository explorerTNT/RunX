namespace RunX.Devices.Domain;

/// <summary>
/// Результат сценария со значением: значение или ошибка домена. Ожидаемые отказы не бросают
/// исключений, поэтому вызывающий проверяет <see cref="IsError"/> и читает <see cref="Error"/>,
/// а значение читает только после проверки.
/// </summary>
/// <remarks>
/// Результат создаётся только фабриками <see cref="Ok"/> и <see cref="Fail"/>.
/// <see cref="ToString"/> значение не выводит: внутри может оказаться токен доступа.
/// </remarks>
/// <typeparam name="T">Тип значения успешного результата.</typeparam>
public readonly struct DevicesResult<T>
{
    private readonly T _value;

    private DevicesResult(T value, DevicesError? error)
    {
        _value = value;
        Error = error;
    }

    /// <summary>Сценарий выполнен.</summary>
    public bool IsSuccess => Error is null;

    /// <summary>Сценарий отклонён.</summary>
    public bool IsError => Error is not null;

    /// <summary>Значение успешного результата.</summary>
    /// <exception cref="InvalidOperationException">Результат с ошибкой: сначала проверяется <see cref="IsError"/>.</exception>
    public T Value => IsSuccess
        ? _value
        : throw new InvalidOperationException($"Результат с ошибкой {Error}: значение недоступно.");

    /// <summary>Ошибка домена или null, если сценарий выполнен.</summary>
    public DevicesError? Error { get; }

    /// <summary>Создаёт успешный результат со значением.</summary>
    public static DevicesResult<T> Ok(T value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new(value, null);
    }

    /// <summary>Создаёт результат с ошибкой и значением по умолчанию.</summary>
    public static DevicesResult<T> Fail(DevicesError error)
    {
        if (!Enum.IsDefined(error))
        {
            throw new ArgumentOutOfRangeException(nameof(error));
        }

        return new(default!, error);
    }

    /// <summary>Возвращает строку для диагностики: значение не выводится.</summary>
    public override string ToString() => IsSuccess ? $"Ok({typeof(T).Name})" : $"Error({Error})";
}
