using System.Buffers.Binary;
using System.Text;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.Protocol.Adapters;

/// <summary>
/// Двоичный читатель потока NEX: значения читаются из памяти в порядке little-endian.
/// </summary>
/// <remarks>
/// Не потокобезопасен: один читатель на один поток данных.
/// Вложенный читатель держит ссылку на родительский: его ошибка чтения поднимается по цепочке
/// родительских потоков до корневого, где её видит код, начавший разбор.
/// </remarks>
public sealed class BinaryStreamReader : IStreamReader
{
    private readonly ReadOnlyMemory<byte> _data;
    private readonly BinaryStreamReader? _parent;
    private int _position;
    private int _depth;
    private EndOfStreamException? _error;

    /// <summary>
    /// Создаёт поток чтения над заданными байтами, привязанный к заданным настройкам.
    /// Байты не копируются: возвращаемые чтением буферы ссылаются на исходные данные, менять их нельзя.
    /// </summary>
    public BinaryStreamReader(ReadOnlyMemory<byte> data, NexSettings settings)
        : this(data, settings, parent: null)
    {
    }

    // Создаёт поток на один уровень вложенности глубже родительского. У корневого потока родителя нет.
    private BinaryStreamReader(ReadOnlyMemory<byte> data, NexSettings settings, BinaryStreamReader? parent)
    {
        ArgumentNullException.ThrowIfNull(settings);

        Settings = settings;
        _data = data;
        _parent = parent;
        _depth = parent is null ? 0 : parent._depth + 1;
    }

    /// <inheritdoc />
    public NexSettings Settings { get; }

    /// <inheritdoc />
    public EndOfStreamException? Error => _error;

    /// <inheritdoc />
    public bool HasError => _error is not null;

    /// <inheritdoc />
    public bool EndOfStream => _position >= _data.Length;

    /// <inheritdoc />
    public int Remaining => _data.Length - _position;

    /// <inheritdoc />
    public ReadOnlyMemory<byte> ReadAll() => ReadBytes(Remaining);

    /// <inheritdoc />
    public ReadOnlyMemory<byte> ReadBytes(long count)
    {
        if (_error is not null || count < 0 || count > _data.Length - _position)
        {
            if (_error is null && count != 0)
            {
                Fail(new EndOfStreamException(
                    $"Обрыв {StreamName}: запрошено {count} байт, доступно {Remaining} (позиция {_position})."));
            }

            return ReadOnlyMemory<byte>.Empty;
        }

        var result = _data.Slice(_position, (int)count);
        _position += (int)count;
        return result;
    }

    /// <inheritdoc />
    public byte ReadU8()
    {
        var bytes = ReadBytes(1);
        return bytes.Length >= 1 ? bytes.Span[0] : (byte)0;
    }

    /// <inheritdoc />
    public ushort ReadU16()
    {
        var bytes = ReadBytes(2);
        return bytes.Length >= 2 ? BinaryPrimitives.ReadUInt16LittleEndian(bytes.Span) : (ushort)0;
    }

    /// <inheritdoc />
    public uint ReadU32()
    {
        var bytes = ReadBytes(4);
        return bytes.Length >= 4 ? BinaryPrimitives.ReadUInt32LittleEndian(bytes.Span) : 0;
    }

    /// <inheritdoc />
    public ulong ReadU64()
    {
        var bytes = ReadBytes(8);
        return bytes.Length >= 8 ? BinaryPrimitives.ReadUInt64LittleEndian(bytes.Span) : 0;
    }

    /// <inheritdoc />
    public sbyte ReadS8() => unchecked((sbyte)ReadU8());

    /// <inheritdoc />
    public short ReadS16() => unchecked((short)ReadU16());

    /// <inheritdoc />
    public int ReadS32() => unchecked((int)ReadU32());

    /// <inheritdoc />
    public long ReadS64() => unchecked((long)ReadU64());

    /// <inheritdoc />
    public float ReadFloat() => BitConverter.UInt32BitsToSingle(ReadU32());

    /// <inheritdoc />
    public double ReadDouble() => BitConverter.UInt64BitsToDouble(ReadU64());

    /// <inheritdoc />
    public bool ReadBool() => ReadU8() != 0;

    /// <inheritdoc />
    public ulong ReadPid() => Settings.PidSize == 8 ? ReadU64() : ReadU32();

    /// <inheritdoc />
    public string ReadString()
    {
        var length = ReadU16();
        if (length == 0)
        {
            return string.Empty;
        }

        var bytes = ReadBytes(length);
        if (bytes.Length < length)
        {
            return string.Empty;
        }

        var span = bytes.Span;
        if (span[span.Length - 1] == 0)
        {
            span = span[..^1];
        }

        return Encoding.UTF8.GetString(span);
    }

    /// <inheritdoc />
    public ReadOnlyMemory<byte> ReadBuffer() => ReadBytes(ReadU32());

    /// <inheritdoc />
    public ReadOnlyMemory<byte> ReadQBuffer() => ReadBytes(ReadU16());

    /// <inheritdoc />
    public uint ReadResult() => ReadU32();

    /// <inheritdoc />
    public ulong ReadDateTime() => ReadU64();

    /// <inheritdoc />
    public StationUrl ReadStationUrl() => StationUrl.Parse(ReadString());

    /// <inheritdoc />
    public IStreamReader ReadSubstream() => new BinaryStreamReader(ReadBuffer(), Settings, this);

    /// <inheritdoc />
    public void ReadStructure(IStructure structure)
    {
        ArgumentNullException.ThrowIfNull(structure);

        foreach (var level in structure.Levels)
        {
            if (Settings.StructHeader)
            {
                _ = ReadU8(); // версия
                var substream = ReadSubstream();
                level.Load?.Invoke(substream);
            }
            else
            {
                level.Load?.Invoke(this);
            }
        }
    }

    /// <inheritdoc />
    public List<T> ReadList<T>(Func<IStreamReader, T> readElement)
    {
        ArgumentNullException.ThrowIfNull(readElement);

        var count = ReadU32();
        if (count > Remaining)
        {
            SetEndOfStreamError($"Счётчик списка {count} больше числа оставшихся байт {Remaining} (позиция {_position}).");
            return [];
        }

        var list = new List<T>();
        for (var i = 0u; i < count; i++)
        {
            list.Add(readElement(this));
        }

        return list;
    }

    /// <inheritdoc />
    public Dictionary<TKey, TValue> ReadMap<TKey, TValue>(
        Func<IStreamReader, TKey> readKey,
        Func<IStreamReader, TValue> readValue)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(readKey);
        ArgumentNullException.ThrowIfNull(readValue);

        var count = ReadU32();
        if (count > Remaining)
        {
            SetEndOfStreamError($"Счётчик словаря {count} больше числа оставшихся байт {Remaining} (позиция {_position}).");
            return [];
        }

        var map = new Dictionary<TKey, TValue>();
        for (var i = 0u; i < count; i++)
        {
            var key = readKey(this);
            map[key] = readValue(this);
        }

        return map;
    }

    /// <inheritdoc />
    public Variant ReadVariant()
    {
        var type = (VariantType)ReadU8();

        switch (type)
        {
            case VariantType.Int64:
                return new Variant { Type = type, Int = ReadS64() };
            case VariantType.Double:
                return new Variant { Type = type, Double = ReadDouble() };
            case VariantType.Bool:
                return new Variant { Type = type, Bool = ReadBool() };
            case VariantType.String:
                return new Variant { Type = type, String = ReadString() };
            case VariantType.DateTime:
                return new Variant { Type = type, Date = new NexDateTime(ReadDateTime()) };
            case VariantType.Uint64:
                return new Variant { Type = type, Uint = ReadU64() };
            default:
                return new Variant { Type = type };
        }
    }

    /// <inheritdoc />
    public (string Name, ReadOnlyMemory<byte> Body) ReadAnyData()
    {
        var name = ReadString();
        _ = ReadU32();
        return (name, ReadBuffer());
    }

    // Название потока в тексте ошибки: по нему видно, что обрыв случился во вложенном потоке.
    private string StreamName => _depth == 0 ? "потока" : "вложенного потока";

    // Запоминает только первую ошибку. Для вложенного потока текст дополняется пометкой.
    private void SetEndOfStreamError(string message) =>
        Fail(new EndOfStreamException(_depth == 0 ? message : $"Вложенный поток: {message}"));

    // Запоминает первую ошибку и передаёт тот же объект ошибки родительскому потоку,
    // пока не дойдёт до корня: один объект на всю цепочку.
    private void Fail(EndOfStreamException error)
    {
        if (_error is not null)
        {
            return;
        }

        _error = error;
        _parent?.Fail(error);
    }
}
