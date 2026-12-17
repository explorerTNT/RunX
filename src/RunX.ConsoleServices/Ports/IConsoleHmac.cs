namespace RunX.ConsoleServices.Ports;

/// <summary>
/// Порт HMAC-SHA256 с общим ключом сервера: подпись и проверка кодов привязки консоли.
/// Ключ знает только сервер, поэтому код без подписи RunX обмен на токены не проходит.
/// Ядро не обращается к библиотеке шифрования напрямую.
/// </summary>
public interface IConsoleHmac
{
    /// <summary>Возвращает код аутентификации SHA-256 данных под ключом: 32 байта.</summary>
    byte[] Sha256(ReadOnlyMemory<byte> key, ReadOnlySpan<byte> data);

    /// <summary>Проверяет код аутентификации за постоянное время.</summary>
    /// <returns>true, если подпись верна; иначе false, в том числе при другой её длине.</returns>
    bool Verify(ReadOnlyMemory<byte> key, ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature);
}
