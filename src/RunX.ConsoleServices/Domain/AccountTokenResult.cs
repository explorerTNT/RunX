namespace RunX.ConsoleServices.Domain;

/// <summary>Результат обмена: токены или отказ <c>invalid_grant</c>.</summary>
/// <param name="Status">Статус обмена.</param>
/// <param name="Tokens">Токены или null при отказе.</param>
public sealed record AccountTokenResult(AccountTokenStatus Status, AccountTokenSet? Tokens)
{
    /// <summary>Создаёт результат с токенами.</summary>
    public static AccountTokenResult Success(AccountTokenSet tokens)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        return new AccountTokenResult(AccountTokenStatus.Ok, tokens);
    }

    /// <summary>Создаёт отказ <c>invalid_grant</c>.</summary>
    public static AccountTokenResult Rejected() => new(AccountTokenStatus.InvalidGrant, null);
}
