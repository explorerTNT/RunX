using RunX.Protocol.Ports;

namespace RunX.ProtocolTests.TestDoubles;

/// <summary>
/// Журнал-перехватчик: запоминает записи, чтобы тест мог проверить их состав.
/// </summary>
internal sealed class CapturingLog : IProtocolLog
{
    private readonly object _gate = new();
    private readonly List<(ProtocolLogLevel Level, string Message)> _entries = [];

    /// <summary>Записи в порядке поступления.</summary>
    public IReadOnlyList<(ProtocolLogLevel Level, string Message)> Entries
    {
        get
        {
            lock (_gate)
            {
                return _entries.ToArray();
            }
        }
    }

    /// <summary>Все записи одним текстом.</summary>
    public string Text => string.Join("\n", Entries.Select(entry => entry.Message));

    /// <inheritdoc />
    public void Write(ProtocolLogLevel level, string message)
    {
        lock (_gate)
        {
            _entries.Add((level, message));
        }
    }
}
