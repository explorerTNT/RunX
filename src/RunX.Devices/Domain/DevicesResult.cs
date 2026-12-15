namespace RunX.Devices.Domain;

/// <summary>
/// Результат сценария без значения: успех или ошибка домена. Ожидаемые отказы не бросают
/// исключений, поэтому вызывающий проверяет <see cref="IsError"/> и читает <see cref="Error"/>.
/// </summary>
/// <remarks>Результат создаётся только фабриками <see cref="Ok"/> и <see cref="Fail"/>.</remarks>
public readonly struct DevicesResult
{
    private DevicesResult(DevicesError? error)
    {
        Error = error;
    }

    /// <summary>Сценарий выполнен.</summary>
    public bool IsSuccess => Error is null;

    /// <summary>Сценарий отклонён.</summary>
    public bool IsError => Error is not null;

    /// <summary>Ошибка домена или null, если сценарий выполнен.</summary>
    public DevicesError? Error { get; }

    /// <summary>Создаёт успешный результат.</summary>
    public static DevicesResult Ok() => new(null);

    /// <summary>Создаёт результат с ошибкой.</summary>
    public static DevicesResult Fail(DevicesError error)
    {
        if (!Enum.IsDefined(error))
        {
            throw new ArgumentOutOfRangeException(nameof(error));
        }

        return new DevicesResult(error);
    }

    /// <summary>Возвращает строку для диагностики. Секретов не содержит.</summary>
    public override string ToString() => IsSuccess ? "Ok" : $"Error({Error})";
}
