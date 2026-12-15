namespace RunX.Devices.Ports;

/// <summary>
/// Порт аудита безопасности: привязка, вызовы, вход по ключу и отзыв. Ожидаемые отказы
/// пишутся сюда, а не в журнал ошибок.
/// </summary>
/// <remarks>
/// События создаются фабриками <see cref="DeviceAuditEvent"/> и не содержат вызовов,
/// подписей, ключей и токенов. Запись может идти из нескольких задач одновременно, реализация
/// должна быть потокобезопасной и не должна бросать исключений.
/// </remarks>
public interface IDeviceAudit
{
    /// <summary>Записывает событие безопасности.</summary>
    ValueTask WriteAsync(DeviceAuditEvent auditEvent, CancellationToken cancellationToken);
}
