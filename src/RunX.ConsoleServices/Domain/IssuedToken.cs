namespace RunX.ConsoleServices.Domain;

/// <summary>Выданный токен: значение токена и срок действия в секундах.</summary>
public sealed class IssuedToken
{
    /// <summary>Создаёт выданный токен.</summary>
    public IssuedToken(string token, long expiresIn)
    {
        ArgumentException.ThrowIfNullOrEmpty(token);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(expiresIn);
        Token = token;
        ExpiresIn = expiresIn;
    }

    /// <summary>Значение токена: компактная запись JWT или строка edge-токена.</summary>
    public string Token { get; }

    /// <summary>Срок действия в секундах с момента выдачи.</summary>
    public long ExpiresIn { get; }

    /// <summary>Не выводит токен.</summary>
    public override string ToString() => $"IssuedToken {{ ExpiresIn = {ExpiresIn}, Length = {Token.Length} }}";
}
