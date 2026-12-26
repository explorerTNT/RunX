namespace RunX.Identity.Domain;

/// <summary>
/// Ошибка домена Identity: единое перечисление для всех сценариев. Сценарии возвращают её
/// в результате, а не бросают исключение.
/// </summary>
public enum IdentityError
{
    /// <summary>Ник не проходит правила: длина или допустимые символы.</summary>
    InvalidNickname = 0,

    /// <summary>Ник уже занят другим аккаунтом (без учёта регистра).</summary>
    NicknameTaken = 1,

    /// <summary>Пароль не проходит политику.</summary>
    WeakPassword = 2,

    /// <summary>Ник неизвестен или пароль неверен: одна ошибка на оба случая.</summary>
    InvalidCredentials = 3,

    /// <summary>Аккаунт отключён.</summary>
    AccountDisabled = 4,

    /// <summary>Аккаунт удалён.</summary>
    AccountDeleted = 5,

    /// <summary>Сессия не найдена по токену или идентификатору.</summary>
    SessionUnknown = 6,

    /// <summary>Срок действия сессии истёк.</summary>
    SessionExpired = 7,

    /// <summary>Сессия отозвана.</summary>
    SessionRevoked = 8,

    /// <summary>Текущий пароль указан неверно.</summary>
    PasswordMismatch = 9,

    /// <summary>Аккаунт изменён конкурентно: сохранённая версия не совпала.</summary>
    ConcurrencyConflict = 10,

    /// <summary>Адрес электронной почты не проходит проверку: пустой, слишком длинный или не вида «локальная часть@домен».</summary>
    InvalidEmail = 11,
}
