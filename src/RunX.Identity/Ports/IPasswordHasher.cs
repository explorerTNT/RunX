using RunX.Identity.Domain;

namespace RunX.Identity.Ports;

/// <summary>
/// Порт хеширования паролей. Ядро не обращается к криптографии напрямую: алгоритм и параметры
/// подключаются адаптером. Пароли и строки хеша реализация в журнал не записывает.
/// </summary>
public interface IPasswordHasher
{
    /// <summary>Хеширует пароль по текущим параметрам. Параметры записываются в строку хеша.</summary>
    ValueTask<PasswordHash> HashAsync(string password, CancellationToken cancellationToken);

    /// <summary>
    /// Проверяет пароль по хешу, беря параметры из строки хеша. Возвращает false, если пароль
    /// неверен, хеш испорчен или его алгоритм не поддерживается.
    /// </summary>
    ValueTask<bool> VerifyAsync(string password, PasswordHash hash, CancellationToken cancellationToken);

    /// <summary>
    /// Возвращает true, если параметры хеша слабее текущих и хеш стоит пересчитать
    /// при следующем успешном входе.
    /// </summary>
    ValueTask<bool> IsOutdatedAsync(PasswordHash hash, CancellationToken cancellationToken);
}
