using System.Buffers.Binary;
using System.Text;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.Protocol.Adapters;

/// <summary>
/// Двоичный писатель потока NEX: значения записываются в память в порядке little-endian.
/// </summary>
/// <remarks>Не потокобезопасен: один писатель на один поток данных.</remarks>
public sealed class BinaryStreamWriter : IStreamWriter
{
    private byte[] _buffer;
    private int _length;

    /// <summary>Создаёт пустой поток записи, привязанный к заданным настройкам.</summary>
    public BinaryStreamWriter(NexSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        Settings = settings;
        _buffer = [];
    }

    /// <inheritdoc />
    public NexSettings Settings { get; }

    /// <inheritdoc />
    public ReadOnlyMemory<byte> Bytes => new(_buffer, 0, _length);

    /// <inheritdoc />
    public byte[] ToArray() => _buffer.AsSpan(0, _length).ToArray();

    /// <inheritdoc />
    public void Write(ReadOnlySpan<byte> data)
    {
        Reserve(data.Length);
        data.CopyTo(_buffer.AsSpan(_length));
        _length += data.Length;
    }

    /// <inheritdoc />
    public void WriteU8(byte value)
    {
        Reserve(1);
        _buffer[_length++] = value;
    }

    /// <inheritdoc />
    public void WriteU16(ushort value)
    {
        Reserve(2);
        BinaryPrimitives.WriteUInt16LittleEndian(_buffer.AsSpan(_length), value);
        _length += 2;
    }

    /// <inheritdoc />
    public void WriteU32(uint value)
    {
        Reserve(4);
        BinaryPrimitives.WriteUInt32LittleEndian(_buffer.AsSpan(_length), value);
        _length += 4;
    }

    /// <inheritdoc />
    public void WriteU64(ulong value)
    {
        Reserve(8);
        BinaryPrimitives.WriteUInt64LittleEndian(_buffer.AsSpan(_length), value);
        _length += 8;
    }

    /// <inheritdoc />
    public void WriteS8(sbyte value) => WriteU8(unchecked((byte)value));

    /// <inheritdoc />
    public void WriteS16(short value) => WriteU16(unchecked((ushort)value));

    /// <inheritdoc />
    public void WriteS32(int value) => WriteU32(unchecked((uint)value));

    /// <inheritdoc />
    public void WriteS64(long value) => WriteU64(unchecked((ulong)value));

    /// <inheritdoc />
    public void WriteFloat(float value) => WriteU32(BitConverter.SingleToUInt32Bits(value));

    /// <inheritdoc />
    public void WriteDouble(double value) => WriteU64(BitConverter.DoubleToUInt64Bits(value));

    /// <inheritdoc />
    public void WriteBool(bool value) => WriteU8(value ? (byte)1 : (byte)0);

    /// <inheritdoc />
    public void WritePid(ulong value)
    {
        if (Settings.PidSize == 8)
        {
            WriteU64(value);
        }
        else
        {
            WriteU32(unchecked((uint)value));
        }
    }

    /// <inheritdoc />
    public void WriteString(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        var byteCount = Encoding.UTF8.GetByteCount(value);
        var length = byteCount + 1;
        if (length > ushort.MaxValue)
        {
            throw new OverflowException(
                $"Строка вместе с завершающим нулём занимает {length} байт, а поле длины NEX String вмещает не более 65535.");
        }

        Reserve(2 + length);
        var span = _buffer.AsSpan(_length, 2 + length);
        BinaryPrimitives.WriteUInt16LittleEndian(span, (ushort)length);
        Encoding.UTF8.GetBytes(value, span[2..]);
        span[2 + byteCount] = 0;
        _length += 2 + length;
    }

    /// <inheritdoc />
    public void WriteBuffer(ReadOnlySpan<byte> value)
    {
        WriteU32((uint)value.Length);
        Write(value);
    }

    /// <inheritdoc />
    public void WriteQBuffer(ReadOnlySpan<byte> value)
    {
        if (value.Length > ushort.MaxValue)
        {
            throw new OverflowException(
                $"Блоб занимает {value.Length} байт, а поле длины NEX qBuffer вмещает не более 65535.");
        }

        WriteU16((ushort)value.Length);
        Write(value);
    }

    /// <inheritdoc />
    public void WriteResult(uint code) => WriteU32(code);

    /// <inheritdoc />
    public void WriteDateTime(ulong value) => WriteU64(value);

    /// <inheritdoc />
    public void WriteDateTime(NexDateTime value) => WriteU64(value.Value);

    /// <inheritdoc />
    public void WriteStationUrl(StationUrl url)
    {
        ArgumentNullException.ThrowIfNull(url);

        WriteString(url.ToString());
    }

    /// <inheritdoc />
    public void WriteStructure(IStructure structure)
    {
        ArgumentNullException.ThrowIfNull(structure);

        foreach (var level in structure.Levels)
        {
            if (Settings.StructHeader)
            {
                // Тело уровня собирается отдельно, чтобы записать его длину перед ним.
                var body = new BinaryStreamWriter(Settings);
                level.Save?.Invoke(body);
                WriteU8(level.Version);
                WriteBuffer(body.Bytes.Span);
            }
            else
            {
                level.Save?.Invoke(this);
            }
        }
    }

    /// <inheritdoc />
    public void WriteList<T>(IReadOnlyCollection<T> list, Action<IStreamWriter, T> writeElement)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(writeElement);

        WriteU32((uint)list.Count);
        foreach (var item in list)
        {
            writeElement(this, item);
        }
    }

    /// <inheritdoc />
    public void WriteMap<TKey, TValue>(
        IReadOnlyDictionary<TKey, TValue> map,
        Action<IStreamWriter, TKey> writeKey,
        Action<IStreamWriter, TValue> writeValue)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(writeKey);
        ArgumentNullException.ThrowIfNull(writeValue);

        WriteU32((uint)map.Count);
        foreach (var pair in map)
        {
            writeKey(this, pair.Key);
            writeValue(this, pair.Value);
        }
    }

    /// <inheritdoc />
    public void WriteVariant(Variant value)
    {
        WriteU8((byte)value.Type);

        switch (value.Type)
        {
            case VariantType.Int64:
                WriteS64(value.Int);
                break;
            case VariantType.Double:
                WriteDouble(value.Double);
                break;
            case VariantType.Bool:
                WriteBool(value.Bool);
                break;
            case VariantType.String:
                WriteString(value.String);
                break;
            case VariantType.DateTime:
                WriteDateTime(value.Date.Value);
                break;
            case VariantType.Uint64:
                WriteU64(value.Uint);
                break;
        }
    }

    /// <inheritdoc />
    public void WriteAnyData(DataHolder holder)
    {
        ArgumentNullException.ThrowIfNull(holder);

        WriteString(holder.Name);

        var body = new BinaryStreamWriter(Settings);
        if (holder.Data is not null)
        {
            body.WriteStructure(holder.Data);
        }

        var bytes = body.Bytes;
        WriteU32((uint)(bytes.Length + 4));
        WriteBuffer(bytes.Span);
    }

    // Гарантирует место ещё для count байт, удваивая буфер при нехватке.
    private void Reserve(int count)
    {
        var required = _length + count;
        if (required > _buffer.Length)
        {
            Array.Resize(ref _buffer, Math.Max(required, _buffer.Length * 2));
        }
    }
}
