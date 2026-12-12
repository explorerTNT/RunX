namespace RunX.Protocol.Domain;

/// <summary>
/// Окно последних обработанных номеров надёжных сообщений. Клиент повторяет пакет, пока
/// не получит подтверждение, и повтор должен получить подтверждение, но не должен уйти
/// в обработку второй раз.
/// </summary>
/// <remarks>Не потокобезопасен: используется только потоком приёма соединения.</remarks>
public sealed class ReceiveSequenceWindow
{
    /// <summary>Сколько номеров помнит окно.</summary>
    public const int Size = 256;

    private readonly ulong[] _marks = new ulong[Size / sizeof(ulong)];

    private ushort _newest;
    private bool _empty = true;

    /// <summary>Проверяет, отмечался ли номер в окне.</summary>
    public bool Contains(ushort sequence)
    {
        if (_empty)
        {
            return false;
        }

        return SequenceOrder.IsWithin(sequence, _newest, Size) && IsMarked(sequence);
    }

    /// <summary>
    /// Отмечает номер. true, если он новый; false, если номер уже отмечался или настолько стар,
    /// что выпал из окна.
    /// </summary>
    public bool TryMark(ushort sequence)
    {
        if (_empty)
        {
            _empty = false;
            _newest = sequence;
            Mark(sequence);
            return true;
        }

        var ahead = SequenceOrder.Distance(_newest, sequence);
        if (ahead != 0 && ahead < SequenceOrder.HalfRange)
        {
            // Номер новее всех виденных: окно сдвигается, и позиции, которые в него входят, очищаются.
            if (ahead >= Size)
            {
                Array.Clear(_marks);
            }
            else
            {
                for (var step = 1; step <= ahead; step++)
                {
                    ClearMark(unchecked((ushort)(_newest + step)));
                }
            }

            _newest = sequence;
            Mark(sequence);
            return true;
        }

        if (!SequenceOrder.IsWithin(sequence, _newest, Size))
        {
            return false;
        }

        if (IsMarked(sequence))
        {
            return false;
        }

        Mark(sequence);
        return true;
    }

    private bool IsMarked(ushort sequence)
    {
        var index = sequence % Size;
        return (_marks[index / sizeof(ulong)] & (1UL << (int)(index % sizeof(ulong)))) != 0;
    }

    private void Mark(ushort sequence)
    {
        var index = sequence % Size;
        _marks[index / sizeof(ulong)] |= 1UL << (int)(index % sizeof(ulong));
    }

    private void ClearMark(ushort sequence)
    {
        var index = sequence % Size;
        _marks[index / sizeof(ulong)] &= ~(1UL << (int)(index % sizeof(ulong)));
    }
}
