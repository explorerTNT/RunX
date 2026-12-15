using RunX.ConsoleServices.Ports;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Уникальный идентификатор токена (<c>jti</c>) и идентификатор ключа (<c>kid</c>):
/// UUID, собранный из 16 байт, с битами версии 4 и варианта, как у настоящих значений.
/// </summary>
internal static class TokenIdentifier
{
    /// <summary>Собирает новый идентификатор из 16 случайных байт генератора.</summary>
    public static string New(IConsoleRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        return Format(random.NextBytes(16));
    }

    /// <summary>Собирает идентификатор из первых 16 байт; остальные байты не используются.</summary>
    public static string Format(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 16)
        {
            throw new ArgumentOutOfRangeException(nameof(bytes), "Идентификатор строится из 16 байт.");
        }

        Span<byte> identifier = stackalloc byte[16];
        bytes[..16].CopyTo(identifier);
        identifier[6] = (byte)((identifier[6] & 0x0F) | 0x40);
        identifier[8] = (byte)((identifier[8] & 0x3F) | 0x80);
        return new Guid(identifier, bigEndian: true).ToString("D");
    }
}
