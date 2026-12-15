namespace RunX.Identity.Domain;

/// <summary>
/// Исключение домена для контрактов, у которых нет канала ошибки: например, порт выдачи
/// сессий для других модулей возвращает готовую сессию и не может вернуть отказ.
/// </summary>
public sealed class IdentityException : InvalidOperationException
{
    /// <summary>Создаёт исключение с ошибкой домена.</summary>
    public IdentityException(IdentityError error)
        : base($"Сценарий Identity отклонён: {error}.")
    {
        Error = error;
    }

    /// <summary>Ошибка домена, из-за которой сценарий отклонён.</summary>
    public IdentityError Error { get; }
}
