namespace RunX.ConsoleServices.Domain;

/// <summary>Результат обмена на токены сервера аккаунтов.</summary>
public enum AccountTokenStatus
{
    /// <summary>Токены выданы.</summary>
    Ok = 0,

    /// <summary>Код, токен обновления или токен сессии неизвестен, истёк или израсходован (<c>invalid_grant</c>).</summary>
    InvalidGrant = 1,
}
