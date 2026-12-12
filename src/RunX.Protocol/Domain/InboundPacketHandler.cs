using RunX.Protocol.Ports;

namespace RunX.Protocol.Domain;

/// <summary>
/// Обработчик входящих пакетов соединения: рукопожатие SYN и CONNECT, подтверждения,
/// сборка данных и разрыв. Все методы вызываются только под семафором приёма соединения.
/// </summary>
internal sealed class InboundPacketHandler
{
    /// <summary>
    /// Наибольший возможный пакет PRUDP-Lite: заголовок 12 байт, опции до 255 байт
    /// и полезная нагрузка до 65535 байт. Хвост чтения длиннее такого пакета является порчей.
    /// </summary>
    private const int MaxPacketSize = 12 + byte.MaxValue + ushort.MaxValue;

    private readonly NexConnection _connection;
    private readonly PrudpHandshake _handshake = new();
    private readonly InboundDataChannel _data = new();
    private byte[] _receiveTail = [];

    public InboundPacketHandler(NexConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        _connection = connection;
    }

    /// <summary>Сбрасывает недочитанный хвост и начатую сборку сообщения.</summary>
    public void Reset()
    {
        _receiveTail = [];
        _data.Reset();
    }

    /// <summary>Разбирает порцию байтов транспорта и обрабатывает пакеты строго по порядку.</summary>
    public async Task ProcessAsync(ReadOnlyMemory<byte> chunk, CancellationToken cancellationToken)
    {
        var result = _connection.Server.Services.PacketDecoder.DecodePackets(Join(_receiveTail, chunk));
        _receiveTail = [];

        if (result.Error is not null)
        {
            // Кадрирование нарушено: буфер сбрасывается, соединение живёт, чистый пакет восстановит разбор.
            _connection.Log(ProtocolLogLevel.Warning, "ошибка разбора пакетов, буфер сброшен.");
            return;
        }

        if (result.Remainder.Length > MaxPacketSize)
        {
            _connection.Log(ProtocolLogLevel.Warning, "недочитанный хвост длиннее любого пакета, буфер сброшен.");
            return;
        }

        // Буфер чтения транспорта используется повторно, поэтому хвост забирается копией.
        _receiveTail = result.Remainder.ToArray();

        foreach (var packet in result.Packets)
        {
            await HandleAsync(packet, cancellationToken);
            if (!_connection.IsAlive)
            {
                break;
            }
        }
    }

    // Дополняет недочитанный хвост новыми байтами.
    private static ReadOnlyMemory<byte> Join(ReadOnlyMemory<byte> tail, ReadOnlyMemory<byte> chunk)
    {
        if (tail.Length == 0)
        {
            return chunk;
        }

        var buffer = new byte[tail.Length + chunk.Length];
        tail.Span.CopyTo(buffer);
        chunk.Span.CopyTo(buffer.AsSpan(tail.Length));
        return buffer;
    }

    private Task HandleAsync(PrudpPacket packet, CancellationToken cancellationToken)
    {
        // Любой пакет доказывает, что клиент жив: отсчёт простоя начинается заново.
        _connection.NoteInbound();

        switch (packet.Type)
        {
            case PrudpPacketType.Syn:
                return packet.HasFlag(PrudpFlags.Ack) ? Task.CompletedTask : HandleSynAsync(packet, cancellationToken);

            case PrudpPacketType.Connect:
                return packet.HasFlag(PrudpFlags.Ack)
                    ? Task.CompletedTask
                    : HandleConnectAsync(packet, cancellationToken);

            case PrudpPacketType.Data:
                return HandleDataAsync(packet, cancellationToken);

            case PrudpPacketType.Ping:
                return HandlePingAsync(packet, cancellationToken);

            case PrudpPacketType.Disconnect:
                return HandleDisconnectAsync(packet, cancellationToken);

            default:
                // Нестандартный тип пакета передаётся зарегистрированному обработчику, а без него игнорируется.
                return HandleCustomAsync(packet, cancellationToken);
        }
    }

    private async Task HandleSynAsync(PrudpPacket packet, CancellationToken cancellationToken)
    {
        _handshake.AcceptSyn(packet, _connection.Settings);
        _connection.Outgoing.SetRoute(_handshake.Route);

        // Подпись соединения создаётся один раз: повторный SYN получает тот же ответ.
        var signature = _handshake.GetOrCreateSignature(_connection.Server.Services.ConnectionSignatures);
        await _connection.Outgoing.SendPacketAsync(_handshake.CreateSynAck(signature), cancellationToken);
    }

    private async Task HandleConnectAsync(PrudpPacket packet, CancellationToken cancellationToken)
    {
        if (_connection.IsConnected)
        {
            // Повтор CONNECT получает тот же ответ без повторного вызова хука OnConnect.
            await _connection.Outgoing.SendPacketAsync(_handshake.CreateConnectAck(), cancellationToken);
            return;
        }

        // Неверная подпись или билет не получают ответа: клиент повторит CONNECT или уйдёт по таймауту.
        var services = _connection.Server.Services;
        if (!_handshake.VerifyConnect(packet, _connection.Settings.AccessKey, services.PacketSignatures))
        {
            _connection.Log(ProtocolLogLevel.Warning, "CONNECT отклонён: подпись пакета не совпала.");
            return;
        }

        var decision = await ValidateTicketAsync(packet.Payload, cancellationToken);
        if (decision is null)
        {
            return;
        }

        await _connection.Outgoing.SendPacketAsync(_handshake.CreateConnectAck(decision.Response), cancellationToken);
        _connection.MarkConnected(decision);
    }

    private async Task<TicketValidationResult?> ValidateTicketAsync(
        ReadOnlyMemory<byte> payload,
        CancellationToken cancellationToken)
    {
        TicketValidationResult decision;
        try
        {
            decision = await _connection.Server.TicketValidator.ValidateAsync(payload, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _connection.Log(
                ProtocolLogLevel.Warning, $"CONNECT отклонён: проверка билета завершилась исключением {ex.GetType().Name}.");
            return null;
        }

        if (!decision.IsAccepted)
        {
            // Причину отказа называет проверка билета: в ней нет ключей и данных запроса.
            var reason = decision.Reason.Length == 0 ? "билет не принят" : decision.Reason;
            _connection.Log(ProtocolLogLevel.Warning, $"CONNECT отклонён: {reason}.");
            return null;
        }

        return decision;
    }

    // Передаёт нестандартный пакет пользовательскому обработчику. Исключение обработчика
    // журналируется без данных пакета и соединение продолжает работать.
    private async Task HandleCustomAsync(PrudpPacket packet, CancellationToken cancellationToken)
    {
        if (!_connection.Server.CustomPackets.TryGet((byte)packet.Type, out var handler))
        {
            return;
        }

        try
        {
            await handler.HandleAsync(_connection, packet, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _connection.Log(
                ProtocolLogLevel.Warning,
                $"обработчик пакета типа {(byte)packet.Type} выбросил исключение {ex.GetType().Name}.");
        }
    }

    private async Task HandleDataAsync(PrudpPacket packet, CancellationToken cancellationToken)
    {
        if (packet.HasFlag(PrudpFlags.MultiAck))
        {
            var multiAck = MultiAck.Parse(packet.Payload);
            if (multiAck is not null)
            {
                _connection.Outgoing.Acknowledge(multiAck.Value);
            }

            return;
        }

        if (packet.HasFlag(PrudpFlags.Ack))
        {
            _connection.Outgoing.Acknowledge(packet.PacketId);
            return;
        }

        // Данные до завершения рукопожатия не обрабатываются и не подтверждаются.
        if (!_connection.IsConnected)
        {
            return;
        }

        if (packet.HasFlag(PrudpFlags.NeedAck))
        {
            await _connection.Outgoing.SendAckAsync(packet, cancellationToken);
        }

        var (status, message) = _data.Accept(packet, _connection.Server.Options.MaxIncomingMessageSize);
        if (status == FragmentStatus.Overflow)
        {
            _connection.Log(ProtocolLogLevel.Warning, "собираемое сообщение превысило предел размера.");
            _connection.CloseCore(NexCloseReason.ProtocolViolation);
        }
        else if (status == FragmentStatus.Complete)
        {
            await _connection.Server.DispatchRmcAsync(_connection, message, cancellationToken);
        }
    }

    private Task HandlePingAsync(PrudpPacket packet, CancellationToken cancellationToken)
    {
        // PING с подтверждением является ответом на серверный PING.
        if (packet.HasFlag(PrudpFlags.Ack) || !packet.HasFlag(PrudpFlags.NeedAck))
        {
            return Task.CompletedTask;
        }

        return _connection.Outgoing.SendAckAsync(packet, cancellationToken);
    }

    private async Task HandleDisconnectAsync(PrudpPacket packet, CancellationToken cancellationToken)
    {
        if (packet.HasFlag(PrudpFlags.Ack))
        {
            return;
        }

        // Клиент повторяет DISCONNECT, пока не получит подтверждение: отправляем его и закрываем транспорт.
        if (packet.HasFlag(PrudpFlags.NeedAck))
        {
            await _connection.Outgoing.SendAckAsync(packet, cancellationToken);
        }

        _connection.CloseCore(NexCloseReason.ClientDisconnected);
    }
}
