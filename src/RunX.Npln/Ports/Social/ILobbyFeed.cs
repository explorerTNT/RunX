using Nn.Npln.Toyohr.V1;

namespace RunX.Npln.Ports;

/// <summary>Ленты сообщений лобби: каждый открытый поток RecvMessage слушает своё лобби.</summary>
public interface ILobbyFeed
{
    /// <summary>Открывает очередь слушателя. Освобождение снимает слушателя: присутствие сообщений в очереди не сохраняется.</summary>
    ILobbyListener Open(string userName, string lobby);

    /// <summary>Ставит сообщение в очереди всех слушателей, которых принимает условие. Возвращает число принявших.</summary>
    int Deliver(ReceivedMessage message, Func<string, string, bool> match);
}
