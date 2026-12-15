namespace RunX.Identity.Ports;

/// <summary>
/// Порт аудита безопасности: успешный и неуспешный вход, смена пароля, отзыв сессий.
/// Ожидаемые ошибки проверки входа пишутся сюда, а не в журнал ошибок.
/// </summary>
/// <remarks>
/// События создаются фабриками <see cref="IdentityAuditEvent"/> и не содержат паролей,
/// токенов и их хешей. Запись может идти из нескольких задач одновременно, реализация
/// должна быть потокобезопасной и не должна бросать исключений.
/// </remarks>
public interface IIdentityAudit
{
    /// <summary>Записывает событие безопасности.</summary>
    ValueTask WriteAsync(IdentityAuditEvent auditEvent, CancellationToken cancellationToken);
}
