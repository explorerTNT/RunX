namespace RunX.Protocol.Domain;

/// <summary>
/// Очередь отправленных надёжных пакетов, ожидающих подтверждения. Номера пакетов 16-битные
/// и заворачиваются через ноль, поэтому снятие с ожидания учитывает модульную арифметику.
/// </summary>
/// <remarks>Не потокобезопасен: доступ выполняется под блокировкой владельца.</remarks>
public sealed class ReliableOutbox
{
    // Порядок в списке совпадает с порядком отправки: номера идут по возрастанию с заворотом через ноль.
    // Элемент: номер пакета, кодированный пакет, время последней отправки и число отправок.
    private readonly List<(ushort Sequence, byte[] Encoded, TimeSpan SentAt, int Transmissions)> _pending = [];

    private ushort _nextSequence = 1;

    /// <summary>Число пакетов, ожидающих подтверждения.</summary>
    public int Count => _pending.Count;

    /// <summary>
    /// Выделяет номер следующего пакета. false, если место в очереди кончилось: клиент
    /// не подтверждает ранее отправленное.
    /// </summary>
    public bool TryReserve(int capacity, out ushort sequence)
    {
        if (_pending.Count >= capacity)
        {
            sequence = 0;
            return false;
        }

        sequence = _nextSequence;
        _nextSequence = unchecked((ushort)(_nextSequence + 1));
        return true;
    }

    /// <summary>Ставит пакет в очередь до его отправки.</summary>
    public void Register(ushort sequence, byte[] encoded, TimeSpan now) =>
        _pending.Add((sequence, encoded, now, 1));

    /// <summary>
    /// Снимает с ожидания все пакеты с номерами вплоть до <paramref name="baseSequence"/> включительно.
    /// </summary>
    /// <remarks>
    /// Сравнение модульное: после заворота счётчика номера 65534, 65535, 0 и 1 лежат до номера 1,
    /// а номер 2 уже после него.
    /// </remarks>
    public void Acknowledge(ushort baseSequence)
    {
        _pending.RemoveAll(entry => SequenceOrder.Distance(entry.Sequence, baseSequence) < SequenceOrder.HalfRange);
    }

    /// <summary>
    /// Снимает с ожидания пакеты сводного подтверждения: всё вплоть до базового номера
    /// и перечисленные номера по отдельности.
    /// </summary>
    public void Acknowledge(MultiAck multiAck)
    {
        Acknowledge(multiAck.BaseSequence);

        foreach (var extra in multiAck.ExtraSequences)
        {
            var sequence = extra;
            _pending.RemoveAll(entry => entry.Sequence == sequence);
        }
    }

    /// <summary>
    /// Выбирает пакеты, у которых истекло время ожидания подтверждения, и увеличивает им счётчик
    /// отправок. false, если у какого-то пакета исчерпаны все <paramref name="maxRetransmissions"/>
    /// повторных отправок.
    /// </summary>
    public bool TryTakeDue(TimeSpan now, TimeSpan interval, int maxRetransmissions, out IReadOnlyList<byte[]> due)
    {
        List<byte[]>? result = null;

        for (var index = 0; index < _pending.Count; index++)
        {
            var entry = _pending[index];
            if (now - entry.SentAt < interval)
            {
                continue;
            }

            if (entry.Transmissions > maxRetransmissions)
            {
                due = Array.Empty<byte[]>();
                return false;
            }

            result ??= [];
            result.Add(entry.Encoded);
            _pending[index] = entry with { SentAt = now, Transmissions = entry.Transmissions + 1 };
        }

        due = result ?? (IReadOnlyList<byte[]>)Array.Empty<byte[]>();
        return true;
    }

    /// <summary>Очищает очередь.</summary>
    public void Clear() => _pending.Clear();
}
