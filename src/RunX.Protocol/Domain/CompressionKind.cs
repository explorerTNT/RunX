namespace RunX.Protocol.Domain;

/// <summary>
/// Сжатие на уровне PRUDP.
/// </summary>
public enum CompressionKind
{
    /// <summary>Без сжатия.</summary>
    None = 0,

    /// <summary>zlib.</summary>
    Zlib = 1,
}
