using RunX.Identity.Domain;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Результат попытки входа или регистрации на странице входа консоли и единого входа по
/// токену: либо выданный код авторизации (в гибридном ответе вместе с идентификатором
/// аккаунта), либо сообщение об ошибке для показа на той же странице.
/// </summary>
public sealed record AccountAuthorizationResult
{
    private AccountAuthorizationResult(AuthorizationCode? code, string? codeValue, string? idToken, string? error)
    {
        Code = code;
        CodeValue = codeValue;
        IdToken = idToken;
        Error = error;
    }

    /// <summary>true, если код авторизации выдан.</summary>
    public bool Granted => Code is not null;

    /// <summary>Выданный код (для хранилища) или null.</summary>
    public AuthorizationCode? Code { get; }

    /// <summary>Значение кода для адреса возврата: существует только в этом ответе, в хранилище лежит хеш.</summary>
    public string? CodeValue { get; }

    /// <summary>Идентификатор аккаунта гибридного ответа единого входа или null.</summary>
    public string? IdToken { get; }

    /// <summary>Сообщение об ошибке на русском или null.</summary>
    public string? Error { get; }

    /// <summary>Создаёт результат с выданным кодом и, для гибридного ответа, идентификатором аккаунта.</summary>
    public static AccountAuthorizationResult Success(AuthorizationCode code, string codeValue, string? idToken = null)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentException.ThrowIfNullOrEmpty(codeValue);
        return new AccountAuthorizationResult(code, codeValue, idToken, null);
    }

    /// <summary>Создаёт результат с сообщением об ошибке.</summary>
    public static AccountAuthorizationResult Failure(string error)
    {
        ArgumentException.ThrowIfNullOrEmpty(error);
        return new AccountAuthorizationResult(null, null, null, error);
    }

    /// <summary>Не выводит значение кода.</summary>
    public override string ToString() => $"AccountAuthorizationResult {{ Granted = {Granted} }}";
}
