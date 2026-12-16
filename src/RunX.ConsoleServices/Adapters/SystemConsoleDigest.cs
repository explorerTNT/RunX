using System.Security.Cryptography;
using RunX.ConsoleServices.Ports;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Дайджест SHA-256 стандартной библиотеки. Используется для вывода идентификаторов
/// и хешей секретов, а не для защиты данных. Потокобезопасен.
/// </summary>
public sealed class SystemConsoleDigest : IConsoleDigest
{
    /// <inheritdoc />
    public byte[] Sha256(ReadOnlySpan<byte> data) => SHA256.HashData(data);
}
