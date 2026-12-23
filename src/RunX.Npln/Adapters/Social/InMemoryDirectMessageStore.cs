using System.Globalization;
using Google.Protobuf.WellKnownTypes;
using Nn.Npln.Messaging.V1;
using RunX.Npln.Domain;
using RunX.Npln.Ports;

namespace RunX.Npln.Adapters;

/// <summary>
/// Очереди личных сообщений в памяти процесса. Порядковый номер позиции служит токеном возобновления:
/// поток, открытый с токеном, получает только то, что пришло позже.
/// </summary>
public sealed class InMemoryDirectMessageStore(SocialOptions options, TimeProvider clock) : IDirectMessageStore
{
    private readonly object _gate = new();
    private readonly Dictionary<string, List<QueuedMessage>> _queues = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<NplnChangeSignal>> _signals = new(StringComparer.Ordinal);
    private long _sequence;

    /// <inheritdoc />
    public INplnChangeSignal Watch(string userName)
    {
        NplnChangeSignal? signal = null;
        signal = new NplnChangeSignal(() => Forget(userName, signal!));
        lock (_gate)
        {
            if (!_signals.TryGetValue(userName, out var signals))
            {
                _signals[userName] = signals = [];
            }

            signals.Add(signal);
        }

        return signal;
    }

    /// <inheritdoc />
    public void EnqueueMessage(string receiverUserName, string senderUserName, RecvMessage message)
    {
        lock (_gate)
        {
            var sequence = Enqueue(receiverUserName, senderUserName, message, null);
            message.MessageResumeToken = sequence.ToString(CultureInfo.InvariantCulture);
        }

        Wake(receiverUserName);
    }

    /// <inheritdoc />
    public void EnqueueAck(string receiverUserName, RecvAck ack)
    {
        lock (_gate)
        {
            var sequence = Enqueue(receiverUserName, string.Empty, null, ack);
            ack.AckResumeToken = sequence.ToString(CultureInfo.InvariantCulture);
        }

        Wake(receiverUserName);
    }

    /// <inheritdoc />
    public IReadOnlyList<RecvMessageResponse> TakePending(string userName, long afterMessage, long afterAck)
    {
        lock (_gate)
        {
            if (!_queues.TryGetValue(userName, out var queue))
            {
                return [];
            }

            var now = clock.GetUtcNow();
            var kept = new List<QueuedMessage>(queue.Count);
            var delivered = new List<RecvMessageResponse>();
            foreach (var item in queue)
            {
                if (now - item.QueuedAt > options.MessageMaxAge)
                {
                    continue;
                }

                if (item.Sequence > (item.Ack is not null ? afterAck : afterMessage))
                {
                    // Установка пустого поля в oneof стирает другое поле, поэтому ответ собирается по одному полю.
                    delivered.Add(item.Ack is not null ? new RecvMessageResponse { Ack = item.Ack } : new RecvMessageResponse { Message = item.Message! });
                    if (item.Ack is not null || item.Message?.MessageBody is not { NeedAck: true })
                    {
                        continue;
                    }
                }

                kept.Add(item);
            }

            _queues[userName] = kept;
            return delivered;
        }
    }

    /// <inheritdoc />
    public void Acknowledge(string userName, string receiverUser, IEnumerable<AckBody> acks)
    {
        var woken = new List<string>();
        lock (_gate)
        {
            if (!_queues.TryGetValue(userName, out var queue))
            {
                return;
            }

            foreach (var ack in acks)
            {
                var index = queue.FindIndex(item => IsAckFor(item, ack));
                if (index < 0)
                {
                    continue;
                }

                var item = queue[index];
                queue.RemoveAt(index);
                var recvAck = new RecvAck
                {
                    Ack = new AckBody { MessageRequestId = ack.MessageRequestId, SenderUser = item.Message!.SenderUser },
                    ReceiverUser = receiverUser,
                    AckSendTime = Timestamp.FromDateTimeOffset(clock.GetUtcNow()),
                };
                recvAck.AckResumeToken = Enqueue(item.From, userName, null, recvAck).ToString(CultureInfo.InvariantCulture);
                if (!woken.Contains(item.From))
                {
                    woken.Add(item.From);
                }
            }
        }

        foreach (var name in woken)
        {
            Wake(name);
        }
    }

    private static bool IsAckFor(QueuedMessage item, AckBody ack) =>
        item.Message?.MessageBody is { NeedAck: true } body
        && body.MessageRequestId == ack.MessageRequestId
        && (ack.SenderUser.Length == 0 || NplnNames.LastSegment(ack.SenderUser) == item.From);

    private long Enqueue(string userName, string from, RecvMessage? message, RecvAck? ack)
    {
        var sequence = ++_sequence;
        if (!_queues.TryGetValue(userName, out var queue))
        {
            _queues[userName] = queue = [];
        }

        queue.Add(new QueuedMessage(sequence, clock.GetUtcNow(), from, message, ack));
        if (queue.Count > options.MessageMaxQueued)
        {
            queue.RemoveRange(0, queue.Count - options.MessageMaxQueued);
        }

        return sequence;
    }

    private void Forget(string userName, NplnChangeSignal signal)
    {
        lock (_gate)
        {
            if (_signals.TryGetValue(userName, out var signals) && signals.Remove(signal) && signals.Count == 0)
            {
                _signals.Remove(userName);
            }
        }
    }

    private void Wake(string userName)
    {
        NplnChangeSignal[] signals;
        lock (_gate)
        {
            signals = _signals.TryGetValue(userName, out var set) ? [.. set] : [];
        }

        foreach (var signal in signals)
        {
            signal.Raise();
        }
    }
}
