namespace RunX.Protocol.Domain;

/// <summary>
/// Сборка входящего сообщения из фрагментов DATA. Фрагменты нумеруются с единицы,
/// а последний фрагмент всегда имеет номер ноль.
/// </summary>
/// <remarks>
/// Транспорт доставляет пакеты по порядку, поэтому сборщик принимает только ожидаемый
/// фрагмент. Повтор уже принятого фрагмента отбрасывается: иначе он попал бы в сообщение
/// второй раз. Первый фрагмент во время сборки означает, что клиент начал сообщение заново.
/// Фрагмент вне порядка прерывает сборку: остальное сообщение отбрасывается до завершителя,
/// а клиент повторит сообщение с начала. Размер собираемого сообщения ограничен, иначе
/// клиент мог бы занять память бесконечным фрагментом.
/// Не потокобезопасен: используется только потоком приёма соединения.
/// </remarks>
public sealed class FragmentAssembler
{
    /// <summary>Номер последнего фрагмента сообщения.</summary>
    public const byte LastFragment = 0;

    /// <summary>Номер первого фрагмента сообщения из нескольких фрагментов.</summary>
    public const byte FirstFragment = 1;

    // Буфер больше этого размера после сброса не удерживается: большое сообщение приходит редко.
    private const int RetainedBufferLimit = 64 * 1024;

    private byte[] _buffer = [];
    private int _length;
    private byte _expected;
    private bool _assembling;
    private bool _discarding;

    /// <summary>
    /// Добавляет фрагмент и возвращает статус вместе с полным сообщением, если оно собралось.
    /// </summary>
    public (FragmentStatus Status, ReadOnlyMemory<byte> Message) Append(PrudpPacket packet, int maxMessageSize)
    {
        var fragmentId = packet.FragmentId;

        // Первый фрагмент начинает сообщение заново даже во время сборки.
        if (fragmentId == FirstFragment)
        {
            if (packet.Payload.Length > maxMessageSize)
            {
                Abandon();
                return (FragmentStatus.Overflow, default);
            }

            _length = 0;
            Append(packet.Payload);
            _expected = 2;
            _assembling = true;
            _discarding = false;
            return (FragmentStatus.Assembling, default);
        }

        if (!_assembling)
        {
            if (_discarding)
            {
                // Остаток прерванного сообщения отбрасывается до его завершителя.
                _discarding = fragmentId != LastFragment;
            }
            else if (fragmentId == LastFragment)
            {
                return (FragmentStatus.Complete, packet.Payload);
            }

            return (FragmentStatus.Ignored, default);
        }

        if (fragmentId == unchecked((byte)(_expected - 1)))
        {
            // Повтор уже принятого фрагмента.
            return (FragmentStatus.Ignored, default);
        }

        if (fragmentId != _expected && fragmentId != LastFragment)
        {
            Abandon();
            return (FragmentStatus.Ignored, default);
        }

        if (_length + packet.Payload.Length > maxMessageSize)
        {
            Abandon();
            return (FragmentStatus.Overflow, default);
        }

        Append(packet.Payload);

        if (fragmentId == LastFragment)
        {
            var message = new byte[_length];
            _buffer.AsSpan(0, _length).CopyTo(message);
            Reset();
            return (FragmentStatus.Complete, message);
        }

        _expected = fragmentId == byte.MaxValue ? LastFragment : (byte)(fragmentId + 1);
        return (FragmentStatus.Assembling, default);
    }

    /// <summary>Сбрасывает начатую сборку.</summary>
    public void Reset()
    {
        _assembling = false;
        _discarding = false;
        _length = 0;
        _expected = 0;

        if (_buffer.Length > RetainedBufferLimit)
        {
            _buffer = [];
        }
    }

    // Прерывает сборку: остаток сообщения ждёт своего завершителя.
    private void Abandon()
    {
        Reset();
        _discarding = true;
    }

    private void Append(ReadOnlySpan<byte> payload)
    {
        if (_buffer.Length < _length + payload.Length)
        {
            Array.Resize(ref _buffer, Math.Max(_length + payload.Length, _buffer.Length * 2));
        }

        payload.CopyTo(_buffer.AsSpan(_length));
        _length += payload.Length;
    }
}
