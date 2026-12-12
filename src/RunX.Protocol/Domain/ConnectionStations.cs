namespace RunX.Protocol.Domain;

/// <summary>
/// Адреса станций соединения. Их сообщает клиент в протоколе защищённого соединения
/// (Register и ReplaceURL) из потока приёма своего соединения, а читают обработчики чужих
/// соединений, например подбор игроков, поэтому доступ идёт под блокировкой.
/// </summary>
/// <remarks>
/// Адреса содержат IP-адрес игрока, потенциально персональные данные: в журнал весь список
/// не записывается.
/// </remarks>
public sealed class ConnectionStations
{
    private readonly object _gate = new();
    private IReadOnlyList<StationUrl> _stations = [];

    /// <summary>Число станций.</summary>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _stations.Count;
            }
        }
    }

    /// <summary>Возвращает копию списка станций. Сами адреса после сохранения не меняются.</summary>
    public IReadOnlyList<StationUrl> All()
    {
        lock (_gate)
        {
            return _stations;
        }
    }

    /// <summary>Заменяет список станций копией заданного списка.</summary>
    public void Set(IEnumerable<StationUrl> stations)
    {
        ArgumentNullException.ThrowIfNull(stations);

        var copy = stations.ToArray();
        lock (_gate)
        {
            _stations = copy;
        }
    }
}
