namespace RunX.ConsoleServices.Ports;

/// <summary>
/// Порт источника ключа подписи токенов: файл PEM, временный ключ или внешнее хранилище.
/// Ключ подготавливается при запуске хоста, поэтому ошибка ключа останавливает хост сразу.
/// </summary>
public interface ITokenKeySource
{
    /// <summary>
    /// true, если ключ создан при этом запуске (файла не было или ключ временный);
    /// false, если прочитан существующий ключ. Имеет смысл после <see cref="GetSigner"/>.
    /// </summary>
    bool CreatedNewKey { get; }

    /// <summary>Читает или создаёт ключ и возвращает подписывающий ключ.</summary>
    /// <exception cref="InvalidOperationException">Ключ не удалось прочитать или сохранить.</exception>
    ITokenSigner GetSigner();
}
