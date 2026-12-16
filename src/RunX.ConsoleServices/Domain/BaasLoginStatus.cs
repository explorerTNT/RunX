namespace RunX.ConsoleServices.Domain;

/// <summary>Результат входа или привязки на сервере аккаунтов консоли.</summary>
public enum BaasLoginStatus
{
    /// <summary>Вход выполнен, токены выданы.</summary>
    Ok = 0,

    /// <summary>Аккаунт устройства неизвестен (выдан настоящим сервером) или пароль неверен.</summary>
    UnknownDeviceAccount = 1,

    /// <summary>Токен приложения из запроса не разбирается.</summary>
    InvalidApplicationToken = 2,

    /// <summary>Поставщик учётной записи не поддерживается.</summary>
    InvalidIdentityProvider = 3,

    /// <summary>Токен учётной записи RunX недействителен или не относится ни к одному аккаунту.</summary>
    InvalidIdToken = 4,

    /// <summary>Аккаунт RunX отключён или удалён.</summary>
    UnavailableAccount = 5,
}
