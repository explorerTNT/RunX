using Nn.Npln.Toyohr.V1;
using RunX.Npln.Ports;

namespace RunX.Npln.Adapters;

/// <summary>
/// Очередь одного слушателя лобби. Заполненная очередь не принимает сообщение: игрок, который не слушает
/// или не успевает, пропускает сообщение, как пропустил бы уведомление лобби.
/// </summary>
internal sealed class LobbyListener(string userName, string lobby, int capacity, Action onDispose) : ILobbyListener
{
    private readonly object _gate = new();
    private readonly Queue<ReceivedMessage> _queue = new();
    private readonly NplnChangeSignal _signal = new();

    public string UserName => userName;

    public string Lobby => lobby;

    /// <summary>Ставит сообщение в очередь. false: очередь заполнена, сообщение пропущено.</summary>
    public bool Offer(ReceivedMessage message)
    {
        lock (_gate)
        {
            if (_queue.Count >= capacity)
            {
                return false;
            }

            _queue.Enqueue(message);
        }

        _signal.Raise();
        return true;
    }

    /// <inheritdoc />
    public async Task<ReceivedMessage?> NextAsync(TimeSpan timeout, TimeProvider clock, CancellationToken cancellationToken)
    {
        if (TryDequeue(out var message))
        {
            return message;
        }

        var arrived = await _signal.WaitAsync(timeout, clock, cancellationToken).ConfigureAwait(false);
        return arrived && TryDequeue(out message) ? message : null;
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        onDispose();
        return ValueTask.CompletedTask;
    }

    private bool TryDequeue(out ReceivedMessage? message)
    {
        lock (_gate)
        {
            message = _queue.Count > 0 ? _queue.Dequeue() : null;
            return message is not null;
        }
    }
}
