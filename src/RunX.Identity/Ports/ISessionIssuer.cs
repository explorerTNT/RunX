using RunX.Identity.Domain;

namespace RunX.Identity.Ports;

/// <summary>
/// Выданная сессия. Токен доступа показывается клиенту один раз: на сервере хранится только его хеш.
/// </summary>
/// <param name="SessionId">Идентификатор сессии.</param>
/// <param name="AccountId">Идентификатор аккаунта.</param>
/// <param name="Kind">Вид сессии.</param>
/// <param name="ExpiresAt">Срок действия сессии.</param>
/// <param name="Token">Секрет доступа для клиента.</param>
public sealed record IssuedSession(ulong SessionId, AccountId AccountId, SessionKind Kind, DateTimeOffset ExpiresAt, string Token)
{
    /// <summary>Не выводит токен доступа: текстовое значение может попасть в журнал или отчёт об ошибке.</summary>
    public override string ToString() =>
        $"IssuedSession {{ SessionId = {SessionId}, AccountId = {AccountId}, Kind = {Kind}, ExpiresAt = {ExpiresAt:O} }}";
}

/// <summary>
/// Порт выдачи и отзыва сессий для других модулей. Реализуется в Identity.
/// </summary>
public interface ISessionIssuer
{
    /// <summary>Создаёт сессию заданного вида для аккаунта и возвращает её вместе с токеном доступа.</summary>
    ValueTask<IssuedSession> IssueAsync(AccountId accountId, SessionKind kind, CancellationToken cancellationToken);

    /// <summary>Отзывает все сессии аккаунта.</summary>
    ValueTask RevokeAllAsync(AccountId accountId, CancellationToken cancellationToken);

    /// <summary>Отзывает сессию по идентификатору, если она принадлежит аккаунту.</summary>
    ValueTask RevokeAsync(AccountId accountId, ulong sessionId, CancellationToken cancellationToken);
}
