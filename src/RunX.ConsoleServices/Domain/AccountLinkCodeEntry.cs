using RunX.Identity.Domain;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Запись хранилища о коде привязки консоли: хеш значения кода, аккаунт, для которого код
/// выдан, и срок действия. Само значение кода сервер не хранит.
/// </summary>
/// <param name="CodeHash">Хеш SHA-256 значения кода в шестнадцатеричной записи.</param>
/// <param name="AccountId">Аккаунт RunX, для которого выдан код.</param>
/// <param name="ExpiresAt">Срок действия кода.</param>
public sealed record AccountLinkCodeEntry(string CodeHash, AccountId AccountId, DateTimeOffset ExpiresAt)
{
    /// <summary>Истёк ли код к моменту <paramref name="now"/>.</summary>
    public bool IsExpiredAt(DateTimeOffset now) => now >= ExpiresAt;
}
