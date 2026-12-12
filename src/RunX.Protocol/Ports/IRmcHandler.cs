using RunX.Protocol.Domain;

namespace RunX.Protocol.Ports;

/// <summary>
/// Порт обработчика запросов RMC одного протокола. Обработчик разбирает тело запроса и собирает
/// ответ через потоки и кодеки; null в ответе означает, что отвечать не нужно.
/// </summary>
/// <remarks>
/// Ошибки чтения тела обработчик проверяет сам, в том числе у вложенных потоков: ошибка
/// вложенного потока не попадает в родительский (см. <see cref="IStreamReader"/>).
/// Непойманное исключение обработчика превращается в ответ с кодом <see cref="ResultCodes.CoreUnknown"/>.
/// Обработчик может вызываться одновременно для разных соединений.
/// </remarks>
public interface IRmcHandler
{
    /// <summary>
    /// Обрабатывает запрос <paramref name="request"/> соединения <paramref name="connection"/>
    /// и возвращает ответ или null.
    /// </summary>
    ValueTask<RmcMessage?> HandleAsync(NexConnection connection, RmcMessage request, CancellationToken cancellationToken);
}
