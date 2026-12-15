using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace RunX.ConsoleServicesTests.Support;

/// <summary>
/// Поставщик журнала, который запоминает все записи всех категорий вместе с текстом
/// исключений. Проверяет, что в журнал не попадает лишнее.
/// </summary>
internal sealed class CapturingLoggerProvider : ILoggerProvider
{
    private readonly ConcurrentQueue<LogRecord> _records = new();

    /// <summary>Все записи в порядке появления.</summary>
    public IReadOnlyList<LogRecord> Records => _records.ToArray();

    /// <inheritdoc />
    public ILogger CreateLogger(string categoryName) => new CapturingLogger(categoryName, this);

    /// <inheritdoc />
    public void Dispose()
    {
    }

    internal void Add(LogLevel level, string category, string message) => _records.Enqueue(new LogRecord(level, category, message));
}
