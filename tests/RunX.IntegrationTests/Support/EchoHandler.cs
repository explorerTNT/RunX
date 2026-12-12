using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.IntegrationTests.Support;

/// <summary>
/// Обработчик-заглушка: отвечает успехом с телом запроса или с телом заданного размера
/// и считает вызовы.
/// </summary>
internal sealed class EchoHandler(int responseSize = 0) : IRmcHandler
{
    private int _calls;

    /// <summary>Число вызовов обработчика.</summary>
    public int Calls => _calls;

    /// <inheritdoc />
    public ValueTask<RmcMessage?> HandleAsync(
        NexConnection connection,
        RmcMessage request,
        CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _calls);
        var body = responseSize > 0 ? new byte[responseSize] : request.Body.ToArray();
        return new ValueTask<RmcMessage?>(
            RmcMessage.CreateSuccess(request.Settings, request.Protocol, request.Method, request.CallId, body));
    }
}
