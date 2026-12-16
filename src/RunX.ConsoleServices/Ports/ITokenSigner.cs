namespace RunX.ConsoleServices.Ports;

/// <summary>
/// Порт криптографии токенов: подпись RS256 (RSASSA-PKCS1-v1_5 с SHA-256), проверка такой
/// подписи и открытые числа ключа для набора ключей. Ядро собирает токен и набор ключей,
/// но не обращается к библиотеке шифрования напрямую.
/// </summary>
public interface ITokenSigner
{
    /// <summary>Идентификатор ключа: тот же в заголовке токена (<c>kid</c>) и в наборе ключей.</summary>
    string Kid { get; }

    /// <summary>Подписывает данные закрытым ключом и возвращает подпись.</summary>
    byte[] Sign(ReadOnlySpan<byte> data);

    /// <summary>Проверяет, что подпись сделана закрытым ключом этого ключа.</summary>
    /// <param name="data">Подписанные данные.</param>
    /// <param name="signature">Проверяемая подпись RS256.</param>
    /// <returns>true, если подпись верна; иначе false, в том числе при неверной длине подписи.</returns>
    bool Verify(ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature);

    /// <summary>
    /// Открытые числа ключа для набора ключей: модуль и экспонента в big-endian без ведущих нулей.
    /// </summary>
    RsaPublicNumbers ExportPublicNumbers();
}
