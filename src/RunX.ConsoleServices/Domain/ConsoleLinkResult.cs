namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Результат запроса на привязку из домашней программы RunX Link: код привязки и ник аккаунта
/// либо сообщение об ошибке. Значение кода существует только в этом ответе, в хранилище лежит его хеш.
/// </summary>
public sealed record ConsoleLinkResult
{
    private ConsoleLinkResult(string? code, string? nickname, string? error)
    {
        Code = code;
        Nickname = nickname;
        Error = error;
    }

    /// <summary>true, если код привязки выдан.</summary>
    public bool Granted => Code is not null;

    /// <summary>Значение кода привязки или null.</summary>
    public string? Code { get; }

    /// <summary>Ник аккаунта в форме для показа или null.</summary>
    public string? Nickname { get; }

    /// <summary>Сообщение об ошибке на русском или null.</summary>
    public string? Error { get; }

    /// <summary>Создаёт результат с выданным кодом.</summary>
    public static ConsoleLinkResult Success(string code, string nickname)
    {
        ArgumentException.ThrowIfNullOrEmpty(code);
        ArgumentException.ThrowIfNullOrEmpty(nickname);
        return new ConsoleLinkResult(code, nickname, null);
    }

    /// <summary>Создаёт результат с сообщением об ошибке.</summary>
    public static ConsoleLinkResult Failure(string error)
    {
        ArgumentException.ThrowIfNullOrEmpty(error);
        return new ConsoleLinkResult(null, null, error);
    }
}
