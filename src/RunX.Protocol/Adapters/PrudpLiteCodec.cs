using System.Buffers.Binary;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.Protocol.Adapters;

/// <summary>
/// Двоичный кодек пакетов PRUDP-Lite: кодировщик и декодер.
/// </summary>
/// <remarks>
/// Пакет: [0x80 magic][u8 размер опций][u16 размер полезной нагрузки]
/// [u8: тип источника в старших четырёх битах, тип назначения в младших]
/// [u8 порт источника][u8 порт назначения][u8 идентификатор фрагмента]
/// [u16: тип в младших четырёх битах, флаги в остальных][u16 идентификатор пакета][опции][полезная нагрузка].
/// Все многобайтовые поля записываются в порядке little-endian.
/// Опция имеет вид [id u8][длина u8][значение].
/// </remarks>
public sealed class PrudpLiteCodec : IPacketEncoder, IPacketDecoder
{
    /// <summary>Первый байт каждого пакета PRUDP-Lite.</summary>
    public const byte Magic = 0x80;

    /// <summary>Фиксированная длина заголовка PRUDP-Lite.</summary>
    public const int HeaderSize = 12;

    /// <summary>
    /// Сериализует пакет PRUDP-Lite.
    /// </summary>
    /// <exception cref="OverflowException">
    /// Полезная нагрузка или блок опций не помещается в своё поле длины.
    /// </exception>
    public byte[] Encode(PrudpPacket packet)
    {
        ArgumentNullException.ThrowIfNull(packet);

        var options = EncodeOptions(packet);
        if (packet.Payload.Length > ushort.MaxValue)
        {
            throw new OverflowException(
                $"Полезная нагрузка занимает {packet.Payload.Length} байт, а поле размера PRUDP-Lite вмещает не более 65535.");
        }

        if (options.Length > byte.MaxValue)
        {
            throw new OverflowException(
                $"Блок опций занимает {options.Length} байт, а поле размера опций PRUDP-Lite вмещает не более 255.");
        }

        var output = new byte[HeaderSize + options.Length + packet.Payload.Length];
        var header = output.AsSpan(0, HeaderSize);

        header[0] = Magic;
        header[1] = (byte)options.Length;
        BinaryPrimitives.WriteUInt16LittleEndian(header[2..], (ushort)packet.Payload.Length);
        header[4] = unchecked((byte)((packet.SourceType << 4) | (packet.DestType & 0xF)));
        header[5] = packet.SourcePort;
        header[6] = packet.DestPort;
        header[7] = packet.FragmentId;
        BinaryPrimitives.WriteUInt16LittleEndian(
            header[8..],
            unchecked((ushort)(((byte)packet.Type & 0xF) | ((ushort)packet.Flags << 4))));
        BinaryPrimitives.WriteUInt16LittleEndian(header[10..], packet.PacketId);

        options.AsSpan().CopyTo(output.AsSpan(HeaderSize));
        packet.Payload.AsSpan().CopyTo(output.AsSpan(HeaderSize + options.Length));
        return output;
    }

    /// <inheritdoc />
    public PacketDecodeResult DecodePackets(ReadOnlyMemory<byte> buffer)
    {
        var packets = new List<PrudpPacket>();

        while (buffer.Length >= HeaderSize)
        {
            var header = buffer.Span;
            if (header[0] != Magic)
            {
                return new PacketDecodeResult(
                    packets,
                    buffer,
                    new InvalidDataException(
                        $"Неверный magic PRUDP-Lite: 0x{header[0]:X2}, ожидается 0x{Magic:X2}."));
            }

            var optionSize = header[1];
            var payloadSize = BinaryPrimitives.ReadUInt16LittleEndian(header[2..]);
            var total = HeaderSize + optionSize + payloadSize;
            if (buffer.Length < total)
            {
                break; // ждём остаток этого пакета
            }

            var typeFlags = BinaryPrimitives.ReadUInt16LittleEndian(header[8..]);
            var packet = new PrudpPacket
            {
                SourceType = (byte)(header[4] >> 4),
                DestType = (byte)(header[4] & 0xF),
                SourcePort = header[5],
                DestPort = header[6],
                FragmentId = header[7],
                Flags = (PrudpFlags)(typeFlags >> 4),
                Type = (PrudpPacketType)(typeFlags & 0xF),
                PacketId = BinaryPrimitives.ReadUInt16LittleEndian(header[10..]),
            };

            var error = DecodeOptions(packet, buffer.Slice(HeaderSize, optionSize).Span);
            if (error is not null)
            {
                return new PacketDecodeResult(packets, buffer, error);
            }

            packet.Payload = buffer.Slice(HeaderSize + optionSize, payloadSize).ToArray();
            packets.Add(packet);
            buffer = buffer[total..];
        }

        return new PacketDecodeResult(packets, buffer, null);
    }

    private static byte[] EncodeOptions(PrudpPacket packet)
    {
        var options = new List<byte>();

        if (packet.Type is PrudpPacketType.Syn or PrudpPacketType.Connect)
        {
            // Младшая версия занимает младший байт u32, набор функций следующие три байта:
            // его старший байт при сдвиге выходит за пределы поля и в линию не попадает.
            var support = new byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian(support, (uint)packet.MinorVersion | (packet.SupportedFunc << 8));
            AddOption(options, (byte)PrudpLiteOption.Support, support);
        }

        if (packet.Type == PrudpPacketType.Syn && packet.HasFlag(PrudpFlags.Ack))
        {
            AddOption(options, (byte)PrudpLiteOption.ConnectionSignature, packet.ConnectionSignature);
        }

        if (packet.Type == PrudpPacketType.Connect && !packet.HasFlag(PrudpFlags.Ack))
        {
            AddOption(options, (byte)PrudpLiteOption.ConnectionSignatureLite, packet.Signature);
        }

        return options.ToArray();
    }

    private static void AddOption(List<byte> options, byte id, byte[]? value)
    {
        // null-значение кодируется как пустая опция, то же самое делает пустой массив.
        var length = value?.Length ?? 0;
        if (length > byte.MaxValue)
        {
            throw new OverflowException(
                $"Опция {id} занимает {length} байт, а поле длины опции PRUDP-Lite вмещает не более 255.");
        }

        options.Add(id);
        options.Add((byte)length);
        if (value is not null)
        {
            options.AddRange(value);
        }
    }

    private static InvalidDataException? DecodeOptions(PrudpPacket packet, ReadOnlySpan<byte> data)
    {
        for (var i = 0; i < data.Length;)
        {
            if (i + 2 > data.Length)
            {
                return new InvalidDataException("Обрезан заголовок опции PRUDP-Lite: не хватает идентификатора или длины.");
            }

            var id = (PrudpLiteOption)data[i];
            var size = data[i + 1];
            i += 2;

            if (i + size > data.Length)
            {
                return new InvalidDataException(
                    $"Обрезано значение опции PRUDP-Lite: опция {(byte)id} объявляет {size} байт, доступно {data.Length - i}.");
            }

            var value = data.Slice(i, size);
            i += size;

            switch (id)
            {
                case PrudpLiteOption.Support when size == 4:
                    var support = BinaryPrimitives.ReadUInt32LittleEndian(value);
                    packet.MinorVersion = (byte)(support & 0xFF);
                    packet.SupportedFunc = support >> 8;
                    break;
                case PrudpLiteOption.ConnectionSignature:
                    packet.ConnectionSignature = value.ToArray();
                    break;
                case PrudpLiteOption.ConnectionSignatureLite:
                    packet.Signature = value.ToArray();
                    break;
            }
        }

        return null;
    }
}
