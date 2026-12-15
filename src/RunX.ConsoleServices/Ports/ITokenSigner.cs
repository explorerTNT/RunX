namespace RunX.ConsoleServices.Ports;

/// <summary>
/// Порт криптографии токенов: подпись RS256 (RSASSA-PKCS1-v1_5 с SHA-256) и открытые числа
/// ключа для набора ключей. Ядро собирает токен и набор ключей, но не обращается к
/// библиотеке шифрования напрямую.
/// </summary>
public interface ITokenSigner
{
    /// <summary>Идентификатор ключа: тот же в заголовке токена (<c>kid</c>) и в наборе ключей.</summary>
    string Kid { get; }

    /// <summary>Подписывает данные закрытым ключом и возвращает подпись.</summary>
    byte[] Sign(ReadOnlySpan<byte> data);

    /// <summary>
    /// Открытые числа ключа для набора ключей: модуль и экспонента в big-endian без ведущих нулей.
    /// </summary>
    RsaPublicNumbers ExportPublicNumbers();
}
