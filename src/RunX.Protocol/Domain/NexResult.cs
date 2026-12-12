namespace RunX.Protocol.Domain;

/// <summary>
/// Код результата NEX. Старший бит (<see cref="ErrorMask"/>) помечает ошибку.
/// </summary>
/// <param name="Code">Сырой код результата.</param>
public readonly record struct NexResult(uint Code)
{
    /// <summary>Маска старшего бита, который помечает ошибку в коде результата.</summary>
    public const uint ErrorMask = 1u << 31;

    /// <summary>Успешный результат: бит ошибки сброшен.</summary>
    public static NexResult SuccessResult(uint code) => new(code & ~ErrorMask);

    /// <summary>Результат с ошибкой: бит ошибки установлен.</summary>
    public static NexResult ErrorResult(uint code) => new(code | ErrorMask);

    /// <summary>Бит ошибки сброшен.</summary>
    public bool IsSuccess => (Code & ErrorMask) == 0;

    /// <summary>Бит ошибки установлен.</summary>
    public bool IsError => (Code & ErrorMask) != 0;
}
