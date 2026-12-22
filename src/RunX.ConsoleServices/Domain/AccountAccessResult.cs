using RunX.Identity.Domain;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Результат проверки учётных данных без выдачи кода авторизации: аккаунт открыт (пароль верен
/// или аккаунт только что создан) либо получено сообщение об ошибке для показа пользователю.
/// </summary>
public sealed record AccountAccessResult
{
    private AccountAccessResult(AccountId? accountId, string? nickname, string? error)
    {
        AccountId = accountId;
        Nickname = nickname;
        Error = error;
    }

    /// <summary>true, если аккаунт открыт.</summary>
    public bool Granted => AccountId is not null;

    /// <summary>Идентификатор открытого аккаунта или null.</summary>
    public AccountId? AccountId { get; }

    /// <summary>Ник аккаунта в форме для показа или null.</summary>
    public string? Nickname { get; }

    /// <summary>Сообщение об ошибке на русском или null.</summary>
    public string? Error { get; }

    /// <summary>Создаёт результат с открытым аккаунтом.</summary>
    public static AccountAccessResult Success(Account account)
    {
        ArgumentNullException.ThrowIfNull(account);
        return new AccountAccessResult(account.Id, account.Nickname.Display, null);
    }

    /// <summary>Создаёт результат с сообщением об ошибке.</summary>
    public static AccountAccessResult Failure(string error)
    {
        ArgumentException.ThrowIfNullOrEmpty(error);
        return new AccountAccessResult(null, null, error);
    }
}
