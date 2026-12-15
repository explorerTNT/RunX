namespace RunX.Devices.Ports;

/// <summary>
/// Вид события безопасности Devices. В событиях нет вызовов, подписей, ключей и токенов.
/// </summary>
public enum DeviceAuditKind
{
    /// <summary>Устройство привязано к аккаунту.</summary>
    DeviceBound = 0,

    /// <summary>Привязка отклонена (задан <c>Error</c>).</summary>
    BindingRejected = 1,

    /// <summary>Выдан вызов для входа по ключу.</summary>
    ChallengeIssued = 2,

    /// <summary>Вызов не выдан: устройство неизвестно или отозвано (задан <c>Error</c>).</summary>
    ChallengeRejected = 3,

    /// <summary>Вход по ключу выполнен.</summary>
    SignInSucceeded = 4,

    /// <summary>Вход по ключу отклонён (задан <c>Error</c>).</summary>
    SignInRejected = 5,

    /// <summary>Устройство отозвано вместе с сессиями.</summary>
    DeviceRevoked = 6,

    /// <summary>Отзыв отклонён (задан <c>Error</c>).</summary>
    RevocationRejected = 7,
}
