namespace RunX.Protocol.Domain;

/// <summary>
/// Шифрование полезной нагрузки PRUDP.
/// </summary>
public enum EncryptionKind
{
    /// <summary>Без шифрования на уровне PRUDP.</summary>
    None = 0,

    /// <summary>RC4.</summary>
    Rc4 = 1,
}
