using System.Globalization;
using RunX.Protocol.Ports;

namespace RunX.Protocol.Adapters;

/// <summary>
/// Журнал, который пишет записи в текстовый поток, например в Console.Out.
/// Записи с уровнем ниже заданного отбрасываются.
/// </summary>
/// <remarks>Потокобезопасен: записи из разных задач не перемешиваются.</remarks>
public sealed class TextWriterProtocolLog : IProtocolLog
{
    private readonly TextWriter _writer;
    private readonly ProtocolLogLevel _minimumLevel;
    private readonly object _gate = new();

    /// <summary>Создаёт журнал над потоком записи.</summary>
    public TextWriterProtocolLog(TextWriter writer, ProtocolLogLevel minimumLevel = ProtocolLogLevel.Information)
    {
        ArgumentNullException.ThrowIfNull(writer);
        _writer = writer;
        _minimumLevel = minimumLevel;
    }

    /// <inheritdoc />
    public void Write(ProtocolLogLevel level, string message)
    {
        if (level < _minimumLevel)
        {
            return;
        }

        var timestamp = DateTime.UtcNow.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);
        var line = $"{timestamp} [{level}] {message}";

        lock (_gate)
        {
            _writer.WriteLine(line);
        }
    }
}
