namespace RunX.Protocol.Domain;

/// <summary>
/// Порядок 16-битных номеров пакетов. Счётчик заворачивается через 65535 в ноль, поэтому
/// обычное сравнение чисел для него неверно: используется расстояние по модулю 65536.
/// </summary>
public static class SequenceOrder
{
    /// <summary>
    /// Половина диапазона счётчика. Расстояние меньше неё означает «вперёд»,
    /// от неё и больше означает «назад».
    /// </summary>
    public const ushort HalfRange = 0x8000;

    /// <summary>Число шагов вперёд от <paramref name="from"/> до <paramref name="to"/> по модулю 65536.</summary>
    public static ushort Distance(ushort from, ushort to) => unchecked((ushort)(to - from));

    /// <summary>
    /// Проверяет, лежит ли <paramref name="value"/> не дальше <paramref name="window"/> шагов
    /// вперёд от <paramref name="start"/> (совпадение считается лежащим).
    /// </summary>
    public static bool IsWithin(ushort start, ushort value, int window) => Distance(start, value) < window;
}
