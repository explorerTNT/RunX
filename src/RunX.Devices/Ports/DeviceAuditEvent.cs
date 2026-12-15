using RunX.Devices.Domain;
using RunX.Identity.Domain;

namespace RunX.Devices.Ports;

/// <summary>
/// Событие безопасности Devices. Создаётся фабриками, которые не принимают ни байтов вызова,
/// ни подписей, ни открытых ключей, ни токенов: в аудит попадают только идентификаторы,
/// виды и коды ошибок.
/// </summary>
/// <param name="Kind">Вид события.</param>
/// <param name="OccurredAt">Время события в UTC.</param>
public sealed record DeviceAuditEvent(DeviceAuditKind Kind, DateTimeOffset OccurredAt)
{
    /// <summary>Устройство, к которому относится событие, или null, если оно неизвестно.</summary>
    public DeviceId? DeviceId { get; init; }

    /// <summary>Аккаунт-владелец или null, если он неизвестен.</summary>
    public AccountId? AccountId { get; init; }

    /// <summary>Идентификатор вызова или null, если событие не о вызове.</summary>
    public ulong? ChallengeId { get; init; }

    /// <summary>Идентификатор выданной сессии или null.</summary>
    public ulong? SessionId { get; init; }

    /// <summary>
    /// Настоящая причина отклонённой операции или null. Вызывающему для некоторых причин
    /// отдаётся общая ошибка <see cref="DevicesError.DeviceUnknown"/>, а здесь пишется истина.
    /// </summary>
    public DevicesError? Error { get; init; }

    /// <summary>Ошибка Identity о состоянии аккаунта, если отказ связан с ним, или null.</summary>
    public IdentityError? IdentityError { get; init; }

    /// <summary>Число отозванных сессий устройства или null.</summary>
    public int? RevokedSessionCount { get; init; }

    /// <summary>Устройство привязано.</summary>
    public static DeviceAuditEvent DeviceBound(DeviceId deviceId, AccountId accountId, DateTimeOffset occurredAt) =>
        new(DeviceAuditKind.DeviceBound, occurredAt) { DeviceId = deviceId, AccountId = accountId };

    /// <summary>Привязка отклонена.</summary>
    public static DeviceAuditEvent BindingRejected(AccountId accountId, DevicesError error, DateTimeOffset occurredAt) =>
        new(DeviceAuditKind.BindingRejected, occurredAt) { AccountId = accountId, Error = error };

    /// <summary>Вызов выдан.</summary>
    public static DeviceAuditEvent ChallengeIssued(
        DeviceId deviceId,
        AccountId accountId,
        ulong challengeId,
        DateTimeOffset occurredAt) =>
        new(DeviceAuditKind.ChallengeIssued, occurredAt)
        {
            DeviceId = deviceId,
            AccountId = accountId,
            ChallengeId = challengeId,
        };

    /// <summary>Вызов не выдан. Устройство и аккаунт null, если ключ неизвестен.</summary>
    public static DeviceAuditEvent ChallengeRejected(
        DevicesError error,
        DateTimeOffset occurredAt,
        DeviceId? deviceId = null,
        AccountId? accountId = null) =>
        new(DeviceAuditKind.ChallengeRejected, occurredAt) { DeviceId = deviceId, AccountId = accountId, Error = error };

    /// <summary>Вход по ключу выполнен.</summary>
    public static DeviceAuditEvent SignInSucceeded(
        DeviceId deviceId,
        AccountId accountId,
        ulong sessionId,
        DateTimeOffset occurredAt) =>
        new(DeviceAuditKind.SignInSucceeded, occurredAt)
        {
            DeviceId = deviceId,
            AccountId = accountId,
            SessionId = sessionId,
        };

    /// <summary>
    /// Вход по ключу отклонён. Устройство и аккаунт null, если устройство не найдено;
    /// <paramref name="identityError"/> задаётся, когда отказ объяснил Identity.
    /// </summary>
    public static DeviceAuditEvent SignInRejected(
        DevicesError error,
        DateTimeOffset occurredAt,
        ulong? challengeId = null,
        DeviceId? deviceId = null,
        AccountId? accountId = null,
        IdentityError? identityError = null) =>
        new(DeviceAuditKind.SignInRejected, occurredAt)
        {
            DeviceId = deviceId,
            AccountId = accountId,
            ChallengeId = challengeId,
            Error = error,
            IdentityError = identityError,
        };

    /// <summary>Устройство отозвано, сессии отозваны.</summary>
    public static DeviceAuditEvent DeviceRevoked(
        DeviceId deviceId,
        AccountId accountId,
        int revokedSessionCount,
        DateTimeOffset occurredAt) =>
        new(DeviceAuditKind.DeviceRevoked, occurredAt)
        {
            DeviceId = deviceId,
            AccountId = accountId,
            RevokedSessionCount = revokedSessionCount,
        };

    /// <summary>Отзыв отклонён.</summary>
    public static DeviceAuditEvent RevocationRejected(
        AccountId accountId,
        DeviceId deviceId,
        DevicesError error,
        DateTimeOffset occurredAt) =>
        new(DeviceAuditKind.RevocationRejected, occurredAt)
        {
            DeviceId = deviceId,
            AccountId = accountId,
            Error = error,
        };
}
