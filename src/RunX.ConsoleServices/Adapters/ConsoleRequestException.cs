namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Отказ разбора запроса консоли: код и текст ошибки протокола. Содержимое запроса не несёт,
/// поэтому сообщение безопасно для журнала.
/// </summary>
public sealed class ConsoleRequestException : Exception
{
    /// <summary>Создаёт отказ с кодом и текстом ошибки протокола.</summary>
    public ConsoleRequestException(string code, string message)
        : base(message)
    {
        ArgumentException.ThrowIfNullOrEmpty(code);
        Code = code;
    }

    /// <summary>Код ошибки протокола: четыре цифры.</summary>
    public string Code { get; }
}
