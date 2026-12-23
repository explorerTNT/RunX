using Microsoft.Extensions.Logging;
using Nn.Npln.Toyohr.V1;
using RunX.Npln.Ports;

namespace RunX.Npln.Adapters;

/// <summary>Слушатели лобби в памяти процесса: кто какие лобби слушает, и доставка сообщений им.</summary>
public sealed class InMemoryLobbyFeed(SocialOptions options, ILogger<InMemoryLobbyFeed> logger) : ILobbyFeed
{
    private readonly object _gate = new();
    private readonly Dictionary<int, LobbyListener> _listeners = [];
    private int _next;

    /// <inheritdoc />
    public ILobbyListener Open(string userName, string lobby)
    {
        lock (_gate)
        {
            var id = ++_next;
            var listener = new LobbyListener(userName, lobby, options.LobbyQueueCapacity, () => Forget(id));
            _listeners[id] = listener;
            return listener;
        }
    }

    /// <inheritdoc />
    public int Deliver(ReceivedMessage message, Func<string, string, bool> match)
    {
        LobbyListener[] listeners;
        lock (_gate)
        {
            listeners = [.. _listeners.Values];
        }

        var delivered = 0;
        foreach (var listener in listeners)
        {
            if (!match(listener.UserName, listener.Lobby))
            {
                continue;
            }

            if (listener.Offer(message))
            {
                delivered++;
            }
            else
            {
                logger.LogWarning("NPLN LobbyMessaging: очередь слушателя заполнена, сообщение для него пропущено.");
            }
        }

        return delivered;
    }

    private void Forget(int id)
    {
        lock (_gate)
        {
            _listeners.Remove(id);
        }
    }
}
