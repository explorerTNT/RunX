using RunX.Protocol.Domain;

namespace RunX.Protocol.Ports;

/// <summary>
/// Порт обработчика запросов RMC одного протокола. Обработчик разбирает тело запроса и собирает
/// ответ через потоки и кодеки; null в ответе означает, что отвечать не нужно.
/// </summary>
/// <remarks>
/// Ошибку чтения тела обработчик проверяет сам: одна проверка <see cref="IStreamReader.HasError"/>
/// у корневого потока в конце разбора покрывает и вложенные потоки, потому что их ошибка
/// попадает в родительский (см. <see cref="IStreamReader.ReadSubstream"/>). Тело с ошибкой
/// чтения обработчики протоколов отвергают ответом с кодом <see cref="ResultCodes.CoreInvalidArgument"/>:
/// диспетчер тело не читает и узнаёт о порче только по этому ответу.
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
