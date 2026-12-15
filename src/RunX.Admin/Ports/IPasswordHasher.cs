namespace RunX.Admin.Ports;

/// <summary>
/// Порт хеширования паролей администраторов. Пароль в открытом виде передаётся только
/// в методы порта и нигде не сохраняется и не записывается в журнал.
/// </summary>
public interface IPasswordHasher
{
    /// <summary>Хеширует пароль с новой случайной солью и возвращает закодированный хеш.</summary>
    string Hash(string password);

    /// <summary>Проверяет пароль по закодированному хешу за постоянное время.</summary>
    bool Verify(string encodedHash, string password);

    /// <summary>Пригоден ли закодированный хеш для проверки: формат и число итераций.</summary>
    bool IsValid(string encodedHash);

    /// <summary>
    /// Выполняет ту же работу, что и <see cref="Verify"/>, но всегда возвращает false.
    /// Нужен при неизвестном имени, чтобы время ответа не выдавало существование администратора.
    /// </summary>
    bool VerifyUnknown(string password);
}
