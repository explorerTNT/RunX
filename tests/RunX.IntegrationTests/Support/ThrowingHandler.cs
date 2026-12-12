using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.IntegrationTests.Support;

/// <summary>
/// Обработчик-заглушка, который всегда бросает исключение с заданным текстом:
/// проверяет, что текст исключения не попадает в журнал.
/// </summary>
internal sealed class ThrowingHandler(string secret) : IRmcHandler
{
    /// <inheritdoc />
    public ValueTask<RmcMessage?> HandleAsync(
        NexConnection connection,
        RmcMessage request,
        CancellationToken cancellationToken) =>
        throw new InvalidOperationException(secret);
}
