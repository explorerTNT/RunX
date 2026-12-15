using Microsoft.Extensions.Logging;

namespace RunX.ConsoleServicesTests.Support;

/// <summary>Журнал одной категории: собирает тексты сообщений и исключений в память.</summary>
internal sealed class CapturingLogger(string category, CapturingLoggerProvider provider) : ILogger
{
    /// <inheritdoc />
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    /// <inheritdoc />
    public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

    /// <inheritdoc />
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        var message = formatter(state, exception);
        if (exception is not null)
        {
            message += " " + exception;
        }

        provider.Add(logLevel, category, message);
    }
}
