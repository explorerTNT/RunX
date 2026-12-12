namespace RunX.Protocol.Ports;

/// <summary>
/// Порт проверки билета на этапе CONNECT. Ядро передаёт ему полезную нагрузку CONNECT (билет)
/// и отправляет клиенту ответ порта. Сама проверка билета в ядро не входит: она подключается адаптером.
/// </summary>
/// <remarks>
/// Исключение порта трактуется как отказ: соединение не устанавливается.
/// Полезная нагрузка билета содержит учётные данные и не записывается в журнал.
/// </remarks>
public interface ITicketValidator
{
    /// <summary>
    /// Проверяет полезную нагрузку CONNECT и решает, принимать ли соединение и что ответить.
    /// </summary>
    ValueTask<TicketValidationResult> ValidateAsync(ReadOnlyMemory<byte> payload, CancellationToken cancellationToken);
}
