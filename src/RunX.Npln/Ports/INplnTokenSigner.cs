namespace RunX.Npln.Ports;

/// <summary>Подпись токенов доступа NPLN вида ES256.</summary>
public interface INplnTokenSigner
{
    /// <summary>Подпись: 64 байта, значения r и s рядом, как требует JWS.</summary>
    byte[] Sign(ReadOnlySpan<byte> data);

    bool Verify(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature);
}
