using RunX.Identity.Domain;

namespace RunX.Identity.Ports;

/// <summary>
/// Событие безопасности Identity. Создаётся фабриками, которые не принимают ни паролей,
/// ни токенов, ни их хешей: в аудит попадают только идентификаторы, виды, состояния и код ошибки.
/// </summary>
/// <param name="Kind">Вид события.</param>
/// <param name="OccurredAt">Время события в UTC.</param>
public sealed record IdentityAuditEvent(IdentityAuditKind Kind, DateTimeOffset OccurredAt)
{
    /// <summary>Аккаунт, к которому относится событие, или null, если он неизвестен.</summary>
    public AccountId? AccountId { get; init; }

    /// <summary>Ник аккаунта в форме для показа или null.</summary>
    public Nickname? Nickname { get; init; }

    /// <summary>Вид сессии или null, если событие не о сессии.</summary>
    public SessionKind? SessionKind { get; init; }

    /// <summary>Идентификатор сессии или null.</summary>
    public ulong? SessionId { get; init; }

    /// <summary>Код ошибки для отклонённых операций или null.</summary>
    public IdentityError? Error { get; init; }

    /// <summary>Прежнее состояние аккаунта при смене состояния или null.</summary>
    public AccountStatus? PreviousStatus { get; init; }

    /// <summary>Новое состояние аккаунта при смене состояния или null.</summary>
    public AccountStatus? NewStatus { get; init; }

    /// <summary>Число затронутых сессий или null.</summary>
    public int? Count { get; init; }

    /// <summary>Аккаунт зарегистрирован.</summary>
    public static IdentityAuditEvent Registered(AccountId accountId, Nickname nickname, DateTimeOffset occurredAt) =>
        new(IdentityAuditKind.Registered, occurredAt) { AccountId = accountId, Nickname = nickname };

    /// <summary>Вход выполнен.</summary>
    public static IdentityAuditEvent SignInSucceeded(
        AccountId accountId,
        Nickname nickname,
        SessionKind kind,
        ulong sessionId,
        DateTimeOffset occurredAt) =>
        new(IdentityAuditKind.SignInSucceeded, occurredAt)
        {
            AccountId = accountId,
            Nickname = nickname,
            SessionKind = kind,
            SessionId = sessionId,
        };

    /// <summary>Вход отклонён. Аккаунт и ник null, если аккаунт не найден.</summary>
    public static IdentityAuditEvent SignInFailed(IdentityError error, DateTimeOffset occurredAt, AccountId? accountId = null, Nickname? nickname = null) =>
        new(IdentityAuditKind.SignInFailed, occurredAt) { AccountId = accountId, Nickname = nickname, Error = error };

    /// <summary>Сессия отозвана или отзыв отклонён.</summary>
    public static IdentityAuditEvent SessionRevoked(AccountId accountId, ulong sessionId, DateTimeOffset occurredAt, IdentityError? error = null) =>
        new(IdentityAuditKind.SessionRevoked, occurredAt) { AccountId = accountId, SessionId = sessionId, Error = error };

    /// <summary>Все сессии аккаунта отозваны.</summary>
    public static IdentityAuditEvent SessionsRevoked(AccountId accountId, int count, DateTimeOffset occurredAt) =>
        new(IdentityAuditKind.SessionsRevoked, occurredAt) { AccountId = accountId, Count = count };

    /// <summary>Пароль изменён.</summary>
    public static IdentityAuditEvent PasswordChanged(AccountId accountId, DateTimeOffset occurredAt) =>
        new(IdentityAuditKind.PasswordChanged, occurredAt) { AccountId = accountId };

    /// <summary>Смена пароля отклонена.</summary>
    public static IdentityAuditEvent PasswordChangeFailed(AccountId accountId, IdentityError error, DateTimeOffset occurredAt) =>
        new(IdentityAuditKind.PasswordChangeFailed, occurredAt) { AccountId = accountId, Error = error };

    /// <summary>Состояние аккаунта изменено или изменение отклонено.</summary>
    public static IdentityAuditEvent AccountStatusChanged(
        AccountId accountId,
        AccountStatus? previousStatus,
        AccountStatus newStatus,
        DateTimeOffset occurredAt,
        IdentityError? error = null) =>
        new(IdentityAuditKind.AccountStatusChanged, occurredAt)
        {
            AccountId = accountId,
            PreviousStatus = previousStatus,
            NewStatus = newStatus,
            Error = error,
        };

    /// <summary>Токен доступа отклонён при проверке.</summary>
    public static IdentityAuditEvent TokenRejected(IdentityError error, DateTimeOffset occurredAt, ulong? sessionId = null) =>
        new(IdentityAuditKind.TokenRejected, occurredAt) { SessionId = sessionId, Error = error };
}
