namespace RunX.Protocol.Domain;

/// <summary>
/// Настройки протокола защищённого соединения. Форма публичной станции зависит от игры:
/// она следует за версией клиентской библиотеки игры, поэтому значения задаются в настройках
/// и значений по умолчанию не имеют.
/// </summary>
public sealed class SecureConnectionOptions
{
    /// <summary>Тип публичной станции (параметр type), который сервер записывает в ответе Register.</summary>
    public required byte PublicStationType { get; init; }

    /// <summary>
    /// Добавлять ли в публичную станцию параметр Pa с адресом: по нему клиентские библиотеки
    /// строят пробу обхода NAT. Играм, которые его не ждут, он не нужен.
    /// </summary>
    public required bool IncludePublicAddress { get; init; }

    /// <summary>Предел числа адресов станций в одном запросе. Не меньше единицы.</summary>
    public int MaxStationUrls { get; init; } = 16;

    // Проверяет значения, при которых список станций может расти без предела по данным клиента.
    internal void EnsureValid()
    {
        if (MaxStationUrls < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(MaxStationUrls), "Предел числа адресов станций должен быть не меньше единицы.");
        }
    }
}
