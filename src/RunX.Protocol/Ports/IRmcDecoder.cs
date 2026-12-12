using RunX.Protocol.Domain;

namespace RunX.Protocol.Ports;

/// <summary>
/// Порт декодера сообщений RMC.
/// </summary>
public interface IRmcDecoder
{
    /// <summary>
    /// Разбирает сообщение RMC вместе с префиксом длины u32. Декодер не выбрасывает исключений
    /// на неверных данных: ошибка возвращается в результате.
    /// </summary>
    RmcParseResult Parse(NexSettings settings, ReadOnlyMemory<byte> data);
}
