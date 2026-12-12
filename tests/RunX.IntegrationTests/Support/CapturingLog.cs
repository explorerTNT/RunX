using System.Collections.Concurrent;
using RunX.Protocol.Ports;

namespace RunX.IntegrationTests.Support;

/// <summary>
/// Журнал-перехватчик: запоминает записи сервера и транспорта, чтобы тест мог проверить их состав.
/// </summary>
internal sealed class CapturingLog : IProtocolLog
{
    private readonly ConcurrentQueue<(ProtocolLogLevel Level, string Message)> _entries = new();

    /// <summary>Записи в порядке поступления.</summary>
    public IReadOnlyList<(ProtocolLogLevel Level, string Message)> Entries => _entries.ToArray();

    /// <summary>Все записи одним текстом.</summary>
    public string Text => string.Join("\n", Entries.Select(entry => entry.Message));

    /// <inheritdoc />
    public void Write(ProtocolLogLevel level, string message) => _entries.Enqueue((level, message));
}
