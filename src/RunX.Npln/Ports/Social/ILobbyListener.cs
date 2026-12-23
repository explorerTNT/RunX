using Nn.Npln.Toyohr.V1;

namespace RunX.Npln.Ports;

/// <summary>Очередь сообщений одного слушателя лобби.</summary>
public interface ILobbyListener : IAsyncDisposable
{
    /// <summary>Следующее сообщение или null, если за срок ничего не пришло.</summary>
    Task<ReceivedMessage?> NextAsync(TimeSpan timeout, TimeProvider clock, CancellationToken cancellationToken);
}
