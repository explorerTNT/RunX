using RunX.Identity.Ports;

namespace RunX.Devices.Domain;

/// <summary>
/// Результат успешного входа по ключу: устройство и выданная сессия вида <c>Device</c>
/// с токеном доступа. Токен показывается клиенту один раз.
/// </summary>
/// <param name="Device">Устройство с обновлённым временем активности.</param>
/// <param name="Session">Выданная сессия.</param>
public sealed record DeviceSignInResult(Device Device, IssuedSession Session)
{
    /// <summary>Не выводит токен доступа: только идентификаторы и срок сессии.</summary>
    public override string ToString() =>
        $"DeviceSignInResult {{ DeviceId = {Device.Id}, SessionId = {Session.SessionId}, Kind = {Session.Kind}, " +
        $"ExpiresAt = {Session.ExpiresAt:O} }}";
}
