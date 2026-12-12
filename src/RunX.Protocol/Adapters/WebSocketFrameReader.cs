using System.Buffers.Binary;

namespace RunX.Protocol.Adapters;

/// <summary>
/// Чтение кадров WebSocket из потока: разбор заголовков, снятие маски и обработка
/// контрольных кадров входящего соединения.
/// </summary>
/// <remarks>
/// Входящее сообщение не собирается целиком: полезная нагрузка двоичного сообщения выдаётся
/// фрагментами, а текстовое читается и отбрасывается. PING получает PONG, кадр закрытия
/// получает ответ, после чего транспорт закрывается.
/// </remarks>
public sealed class WebSocketFrameReader
{
    private readonly Stream _stream;
    private readonly WebSocketFrameWriter _writer;
    private readonly Action _closeTransport;
    private readonly byte[] _header = new byte[WebSocketFrame.MaxHeaderSize];
    private readonly byte[] _mask = new byte[4];
    private readonly byte[] _control = new byte[WebSocketFrame.ShortPayloadLimit];
    private int _remaining;
    private int _maskOffset;
    private byte _opcode;
    private bool _fragmented;
    private bool _finished;

    /// <summary>
    /// Создаёт читателя над защищённым потоком. Ответы на контрольные кадры пишутся через
    /// <paramref name="writer"/>, а <paramref name="closeTransport"/> закрывает транспорт
    /// без кадра закрытия.
    /// </summary>
    public WebSocketFrameReader(Stream stream, WebSocketFrameWriter writer, Action closeTransport)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(closeTransport);

        _stream = stream;
        _writer = writer;
        _closeTransport = closeTransport;
    }

    /// <summary>
    /// Читает очередную порцию полезной нагрузки двоичного сообщения и возвращает её размер.
    /// Ноль означает, что транспорт закрыт: сбой равнозначен закрытию, и читатель закрывает
    /// транспорт сам.
    /// </summary>
    public async Task<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        if (buffer.Length == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(buffer), "Буфер чтения не может быть пустым.");
        }

        try
        {
            while (!_finished)
            {
                if (_remaining == 0)
                {
                    await ReadNextFrameAsync(cancellationToken);
                    continue;
                }

                var count = Math.Min(buffer.Length, _remaining);
                var chunk = buffer[..count];
                await _stream.ReadExactlyAsync(chunk, cancellationToken);
                WebSocketFrame.ApplyMask(chunk.Span, _mask, _maskOffset);
                _remaining -= count;
                _maskOffset = (_maskOffset + count) & 3;

                // Ядру уходят только двоичные данные: текстовое сообщение читается и отбрасывается.
                if (_opcode == WebSocketFrame.BinaryOpcode)
                {
                    return count;
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (WebSocketFrameWriter.IsTransportFailure(ex))
        {
            _closeTransport();
        }

        return 0;
    }

    // Читает заголовок следующего кадра; контрольные кадры обрабатываются на месте.
    private async Task ReadNextFrameAsync(CancellationToken cancellationToken)
    {
        await _stream.ReadExactlyAsync(_header.AsMemory(0, 2), cancellationToken);
        var fin = (_header[0] & 0x80) != 0;
        var opcode = (byte)(_header[0] & 0x0F);

        // Расширения не согласованы, поэтому биты RSV обязаны быть нулями.
        // RFC 6455 требует, чтобы кадры клиента были маскированы.
        if ((_header[0] & 0x70) != 0 || (_header[1] & 0x80) == 0)
        {
            await FailAsync();
            return;
        }

        var lengthCode = (int)(_header[1] & 0x7F);
        int length;
        switch (lengthCode)
        {
            case WebSocketFrame.MediumLengthCode:
                await _stream.ReadExactlyAsync(_header.AsMemory(2, 2), cancellationToken);
                length = BinaryPrimitives.ReadUInt16BigEndian(_header.AsSpan(2, 2));
                break;

            case WebSocketFrame.LongLengthCode:
                await _stream.ReadExactlyAsync(_header.AsMemory(2, 8), cancellationToken);
                var extended = BinaryPrimitives.ReadUInt64BigEndian(_header.AsSpan(2, 8));
                if (extended > int.MaxValue)
                {
                    await FailAsync();
                    return;
                }

                length = (int)extended;
                break;

            default:
                length = lengthCode;
                break;
        }

        await _stream.ReadExactlyAsync(_mask, cancellationToken);

        if (WebSocketFrame.IsControl(opcode))
        {
            await ReadControlFrameAsync(opcode, fin, length, cancellationToken);
            return;
        }

        // Кадр продолжения допустим только внутри начатого сообщения,
        // а новый кадр данных только вне его.
        var isContinuation = opcode == WebSocketFrame.ContinuationOpcode;
        if (opcode is not (WebSocketFrame.BinaryOpcode or WebSocketFrame.TextOpcode or WebSocketFrame.ContinuationOpcode)
            || isContinuation != _fragmented)
        {
            await FailAsync();
            return;
        }

        if (!isContinuation)
        {
            _opcode = opcode;
        }

        _remaining = length;
        _maskOffset = 0;
        _fragmented = !fin;
    }

    private async Task ReadControlFrameAsync(byte opcode, bool fin, int length, CancellationToken cancellationToken)
    {
        // Контрольный кадр не фрагментируется и несёт не больше 125 байт.
        if (!fin || length > WebSocketFrame.ShortPayloadLimit)
        {
            await FailAsync();
            return;
        }

        var payload = ReadOnlyMemory<byte>.Empty;
        if (length > 0)
        {
            var chunk = _control.AsMemory(0, length);
            await _stream.ReadExactlyAsync(chunk, cancellationToken);
            WebSocketFrame.ApplyMask(chunk.Span, _mask, 0);
            payload = chunk;
        }

        switch (opcode)
        {
            case WebSocketFrame.CloseOpcode:
                await AnswerCloseAsync(payload);
                break;

            case WebSocketFrame.PingOpcode:
                await _writer.SendAsync(WebSocketFrame.PongOpcode, payload, cancellationToken);
                break;

            case WebSocketFrame.PongOpcode:
                break;

            default:
                await FailAsync();
                break;
        }
    }

    // Отвечает на кадр закрытия тем же кодом и закрывает транспорт.
    private async Task AnswerCloseAsync(ReadOnlyMemory<byte> payload)
    {
        _finished = true;

        // Кадр длиной в один байт является ошибкой протокола: в ответ уходит код 1002.
        var answer = payload.Length switch
        {
            0 => ReadOnlyMemory<byte>.Empty,
            1 => WebSocketFrame.ProtocolErrorClosePayload.ToArray(),
            _ => payload[..sizeof(ushort)],
        };

        try
        {
            await _writer.SendAsync(WebSocketFrame.CloseOpcode, answer, CancellationToken.None);
        }
        catch (Exception ex) when (WebSocketFrameWriter.IsTransportFailure(ex))
        {
            // Соединение уже разорвано: остаётся закрыть транспорт.
        }

        _closeTransport();
    }

    // Кадр с нарушением протокола получает код 1002, после чего транспорт закрывается.
    private async Task FailAsync()
    {
        _finished = true;

        try
        {
            await _writer.SendAsync(
                WebSocketFrame.CloseOpcode,
                WebSocketFrame.ProtocolErrorClosePayload.ToArray(),
                CancellationToken.None);
        }
        catch (Exception ex) when (WebSocketFrameWriter.IsTransportFailure(ex))
        {
            // Соединение уже разорвано: остаётся закрыть транспорт.
        }

        _closeTransport();
    }
}
