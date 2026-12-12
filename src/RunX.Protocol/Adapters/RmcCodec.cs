using System.Buffers.Binary;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.Protocol.Adapters;

/// <summary>
/// Двоичный кодек сообщений RMC: кодировщик и декодер. Тело сообщения собирается и разбирается
/// через потоковые порты, поэтому кодек зависит только от фабрики потоков.
/// </summary>
/// <remarks>
/// В линии сообщение начинается с префикса длины u32, за которым следуют:
/// байт протокола (старший бит 0x80 означает запрос; значение 0x7F является escape-кодом,
/// после которого идёт u16 с номером протокола); далее для запроса u32 номера вызова, u32 номера метода
/// и тело; для ответа логический байт успеха, при успехе u32 номера вызова, u32 номера метода
/// с установленным битом 0x8000 и тело, при ошибке u32 кода результата и u32 номера вызова.
/// </remarks>
public sealed class RmcCodec : IRmcEncoder, IRmcDecoder
{
    private const byte RequestFlag = 0x80;

    private const byte ProtocolEscape = 0x7F;

    private const uint MethodSuccessBit = 0x8000;

    private readonly IStreamFactory _streams;

    /// <summary>Создаёт кодек, который собирает и разбирает тела сообщений через заданную фабрику потоков.</summary>
    public RmcCodec(IStreamFactory streams)
    {
        ArgumentNullException.ThrowIfNull(streams);

        _streams = streams;
    }

    /// <inheritdoc />
    public byte[] Encode(RmcMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        var stream = _streams.CreateWriter(message.Settings);
        var flag = message.Mode == RmcMode.Request ? RequestFlag : (byte)0;

        // Номер меньше 0x80 кодируется одним байтом вместе с флагом запроса.
        // Начиная с 0x80 пишется escape-код 0x7F с флагом запроса, а номер идёт следующим u16.
        if (message.Protocol < 0x80)
        {
            stream.WriteU8((byte)(message.Protocol | flag));
        }
        else
        {
            stream.WriteU8((byte)(ProtocolEscape | flag));
            stream.WriteU16(message.Protocol);
        }

        if (message.Mode == RmcMode.Request)
        {
            stream.WriteU32(message.CallId);
            stream.WriteU32(message.Method);
            stream.Write(message.Body.Span);
        }
        else if (message.IsError)
        {
            stream.WriteBool(false);
            stream.WriteU32(message.Result | NexResult.ErrorMask);
            stream.WriteU32(message.CallId);
        }
        else
        {
            stream.WriteBool(true);
            stream.WriteU32(message.CallId);
            stream.WriteU32(message.Method | MethodSuccessBit);
            stream.Write(message.Body.Span);
        }

        var payload = stream.Bytes;
        var output = new byte[4 + payload.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(output, (uint)payload.Length);
        payload.Span.CopyTo(output.AsSpan(4));
        return output;
    }

    /// <inheritdoc />
    public RmcParseResult Parse(NexSettings settings, ReadOnlyMemory<byte> data)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var reader = _streams.CreateReader(data, settings);
        var length = reader.ReadU32();
        if (length != data.Length - 4)
        {
            return new RmcParseResult(
                null,
                new InvalidDataException(
                    $"Размер RMC не совпадает с фактическим: в заголовке {length}, фактически {data.Length - 4}."));
        }

        // Старший бит запроса сбрасывается: остаётся номер протокола либо escape-код 0x7F.
        var protocolByte = reader.ReadU8();
        var protocol = (ushort)(protocolByte & 0x7F);
        if (protocol == ProtocolEscape)
        {
            protocol = reader.ReadU16();
        }

        RmcMessage message;
        if ((protocolByte & RequestFlag) != 0)
        {
            message = new RmcMessage
            {
                Settings = settings,
                Mode = RmcMode.Request,
                Protocol = protocol,
                CallId = reader.ReadU32(),
                Method = reader.ReadU32(),
                Body = reader.ReadAll(),
            };
        }
        else if (reader.ReadBool())
        {
            message = new RmcMessage
            {
                Settings = settings,
                Mode = RmcMode.Response,
                Protocol = protocol,
                CallId = reader.ReadU32(),
                Method = reader.ReadU32() & ~MethodSuccessBit,
                Body = reader.ReadAll(),
            };
        }
        else
        {
            message = new RmcMessage
            {
                Settings = settings,
                Mode = RmcMode.Response,
                Protocol = protocol,
                IsError = true,
                Result = reader.ReadU32(),
                CallId = reader.ReadU32(),
            };
        }

        return new RmcParseResult(message, reader.Error);
    }
}
