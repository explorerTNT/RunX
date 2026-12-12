using System.Collections.Concurrent;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests.TestDoubles;

/// <summary>
/// Обработчик-заглушка: запоминает запросы и отвечает так, как задано делегатом.
/// Без делегата возвращает успех с телом запроса.
/// </summary>
internal sealed class RecordingHandler(
    Func<NexConnection, RmcMessage, CancellationToken, ValueTask<RmcMessage?>>? handle = null) : IRmcHandler
{
    private readonly ConcurrentQueue<RmcMessage> _requests = new();

    /// <summary>Запросы, дошедшие до обработчика, в порядке поступления.</summary>
    public IReadOnlyList<RmcMessage> Requests => _requests.ToArray();

    /// <inheritdoc />
    public ValueTask<RmcMessage?> HandleAsync(
        NexConnection connection,
        RmcMessage request,
        CancellationToken cancellationToken)
    {
        _requests.Enqueue(request);
        return handle?.Invoke(connection, request, cancellationToken)
            ?? new ValueTask<RmcMessage?>(
                RmcMessage.CreateSuccess(
                    request.Settings, request.Protocol, request.Method, request.CallId, request.Body));
    }
}
