namespace RunX.Protocol.Adapters;

/// <summary>
/// Поток с предписанными байтами: сначала отдаёт заданный префикс, затем читает из внутреннего
/// потока. Нужен, когда первые байты уже прочитаны для проверки заголовка, а дальше их должен
/// прочитать следующий слой, например TLS.
/// </summary>
public sealed class PrefixStream : Stream
{
    private readonly Stream _inner;
    private readonly byte[] _prefix;
    private int _position;

    /// <summary>Создаёт поток, который начинает с <paramref name="prefix"/>, а затем читает <paramref name="inner"/>.</summary>
    public PrefixStream(Stream inner, ReadOnlySpan<byte> prefix)
    {
        ArgumentNullException.ThrowIfNull(inner);
        _inner = inner;
        _prefix = prefix.ToArray();
    }

    /// <inheritdoc />
    public override bool CanRead => _inner.CanRead;

    /// <inheritdoc />
    public override bool CanSeek => false;

    /// <inheritdoc />
    public override bool CanWrite => _inner.CanWrite;

    /// <inheritdoc />
    public override long Length => throw new NotSupportedException();

    /// <inheritdoc />
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <inheritdoc />
    public override int Read(byte[] buffer, int offset, int count)
    {
        var fromPrefix = ReadPrefix(buffer.AsSpan(offset, count));
        if (fromPrefix == count)
        {
            return fromPrefix;
        }

        return fromPrefix + _inner.Read(buffer, offset + fromPrefix, count - fromPrefix);
    }

    /// <inheritdoc />
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        var fromPrefix = ReadPrefix(buffer.Span);
        if (fromPrefix > 0)
        {
            return fromPrefix;
        }

        return await _inner.ReadAsync(buffer, cancellationToken);
    }

    /// <inheritdoc />
    public override void Write(byte[] buffer, int offset, int count) => _inner.Write(buffer, offset, count);

    /// <inheritdoc />
    public override ValueTask WriteAsync(
        ReadOnlyMemory<byte> buffer,
        CancellationToken cancellationToken = default) =>
        _inner.WriteAsync(buffer, cancellationToken);

    /// <inheritdoc />
    public override void Flush() => _inner.Flush();

    /// <inheritdoc />
    public override Task FlushAsync(CancellationToken cancellationToken) => _inner.FlushAsync(cancellationToken);

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    /// <inheritdoc />
    public override void SetLength(long value) => throw new NotSupportedException();

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _inner.Dispose();
        }

        base.Dispose(disposing);
    }

    /// <inheritdoc />
    public override async ValueTask DisposeAsync()
    {
        await _inner.DisposeAsync();
        await base.DisposeAsync();
    }

    // Отдаёт очередную часть префикса и возвращает её размер.
    private int ReadPrefix(Span<byte> destination)
    {
        var count = Math.Min(destination.Length, _prefix.Length - _position);
        _prefix.AsSpan(_position, count).CopyTo(destination);
        _position += count;
        return count;
    }
}
