using Nn.Npln.Messaging.V1;

namespace RunX.Npln.Ports;

/// <summary>
/// Очереди личных сообщений и подтверждений по игрокам. Сообщение с подтверждением ждёт в очереди,
/// пока получатель его не подтвердит; остальные выдаются один раз.
/// </summary>
public interface IDirectMessageStore
{
    /// <summary>Сигнал на появление сообщения или подтверждения в очереди игрока. Освобождение снимает подписку.</summary>
    INplnChangeSignal Watch(string userName);

    /// <summary>Ставит сообщение в очередь получателя. Токен возобновления сообщения назначает хранилище.</summary>
    void EnqueueMessage(string receiverUserName, string senderUserName, RecvMessage message);

    /// <summary>Ставит подтверждение в очередь отправителя исходного сообщения. Токен возобновления назначает хранилище.</summary>
    void EnqueueAck(string receiverUserName, RecvAck ack);

    /// <summary>
    /// Достаёт из очереди игрока недоставленное после точек возобновления. Просроченное выбрасывается,
    /// выданное без подтверждения удаляется.
    /// </summary>
    IReadOnlyList<RecvMessageResponse> TakePending(string userName, long afterMessage, long afterAck);

    /// <summary>
    /// Подтверждает сообщения, которые игрок держит с ожиданием подтверждения, и ставит отправителям подтверждения.
    /// Подтверждение чужого сообщения игнорируется.
    /// </summary>
    void Acknowledge(string userName, string receiverUser, IEnumerable<AckBody> acks);
}
