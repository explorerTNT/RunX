namespace RunX.Identity.Ports;

/// <summary>
/// Вид события безопасности Identity. В событиях нет паролей и токенов.
/// </summary>
public enum IdentityAuditKind
{
    /// <summary>Аккаунт зарегистрирован.</summary>
    Registered = 0,

    /// <summary>Вход выполнен.</summary>
    SignInSucceeded = 1,

    /// <summary>Вход отклонён: неверные учётные данные или состояние аккаунта.</summary>
    SignInFailed = 2,

    /// <summary>Отзыв одной сессии. <c>Error</c> задан, если отзыв отклонён.</summary>
    SessionRevoked = 3,

    /// <summary>Отзыв всех сессий аккаунта (кроме оставленной).</summary>
    SessionsRevoked = 4,

    /// <summary>Пароль изменён.</summary>
    PasswordChanged = 5,

    /// <summary>Смена пароля отклонена.</summary>
    PasswordChangeFailed = 6,

    /// <summary>Состояние аккаунта изменено или изменение отклонено (тогда задан <c>Error</c>).</summary>
    AccountStatusChanged = 7,

    /// <summary>Токен доступа отклонён при проверке.</summary>
    TokenRejected = 8,
}
