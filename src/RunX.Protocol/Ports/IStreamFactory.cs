using RunX.Protocol.Domain;

namespace RunX.Protocol.Ports;

/// <summary>
/// Порт создания потоков чтения и записи. Нужен кодеку RMC и обработчикам, которые собирают
/// или разбирают тела сообщений.
/// </summary>
public interface IStreamFactory
{
    /// <summary>Создаёт пустой поток записи, привязанный к заданным настройкам.</summary>
    IStreamWriter CreateWriter(NexSettings settings);

    /// <summary>Создаёт поток чтения над заданными байтами, привязанный к заданным настройкам.</summary>
    IStreamReader CreateReader(ReadOnlyMemory<byte> data, NexSettings settings);
}
