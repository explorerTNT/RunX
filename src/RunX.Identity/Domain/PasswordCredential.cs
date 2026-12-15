namespace RunX.Identity.Domain;

/// <summary>
/// Учётные данные аккаунта: хеш пароля и время изменения. Пароля в открытом виде здесь нет.
/// </summary>
public sealed record PasswordCredential
{
    /// <summary>Создаёт учётные данные.</summary>
    public PasswordCredential(AccountId accountId, PasswordHash hash, DateTimeOffset changedAt)
    {
        if (accountId.IsNone)
        {
            throw new ArgumentException("Аккаунт учётных данных не задан.", nameof(accountId));
        }

        ArgumentNullException.ThrowIfNull(hash);

        AccountId = accountId;
        Hash = hash;
        ChangedAt = changedAt;
    }

    /// <summary>Идентификатор аккаунта.</summary>
    public AccountId AccountId { get; }

    /// <summary>Хеш пароля. Строку хеша в журнал не записывать.</summary>
    public PasswordHash Hash { get; }

    /// <summary>Время последней смены пароля в UTC.</summary>
    public DateTimeOffset ChangedAt { get; }
}
