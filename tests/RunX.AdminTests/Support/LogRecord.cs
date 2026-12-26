using Microsoft.Extensions.Logging;

namespace RunX.AdminTests.Support;

/// <summary>Одна запись журнала: уровень, категория и готовый текст сообщения.</summary>
internal sealed record LogRecord(LogLevel Level, string Category, string Message);
