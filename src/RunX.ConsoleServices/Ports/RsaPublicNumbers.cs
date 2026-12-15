namespace RunX.ConsoleServices.Ports;

/// <summary>Открытые числа ключа RSA: модуль и экспонента в big-endian без ведущих нулей.</summary>
/// <param name="Modulus">Модуль ключа.</param>
/// <param name="Exponent">Открытая экспонента, обычно 65537.</param>
public sealed record RsaPublicNumbers(ReadOnlyMemory<byte> Modulus, ReadOnlyMemory<byte> Exponent);
