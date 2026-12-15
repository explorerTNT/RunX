namespace RunX.Identity.Ports;

/// <summary>
/// Порт источника случайности: идентификаторы аккаунтов, сессий и устройств, соли, токены и вызовы.
/// Реализация обязана использовать стойкий генератор случайных чисел.
/// </summary>
public interface ISecretGenerator
{
    /// <summary>Возвращает случайное 64-битное число, не равное нулю.</summary>
    ulong NextUInt64();

    /// <summary>Возвращает массив случайных байтов заданной длины.</summary>
    byte[] NextBytes(int length);
}
