namespace RunX.Protocol.Adapters;

/// <summary>
/// Потоковый шифр RC4: ключевая последовательность складывается по XOR с данными. Шифрование
/// и расшифровка выполняются одной операцией.
/// </summary>
/// <remarks>
/// В . этого шифра нет, а сторонние пакеты в проект не добавляются, поэтому алгоритм записан
/// здесь по стандартной схеме из двух шагов: перемешивание таблицы ключом и выработка ключевой
/// последовательности.
/// RC4 криптографически нестойкий и применяется исключительно для совместимости с протоколом
/// билетов, а не для защиты данных: клиент расшифровывает билет тем же алгоритмом, и заменить
/// его нельзя. Целостность блоба проверяется отдельно контрольной суммой HMAC-MD5 до расшифровки.
/// Метод не хранит состояния между вызовами, поэтому потокобезопасен.
/// </remarks>
internal static class Rc4Cipher
{
    private const int TableSize = 256;

    /// <summary>Возвращает данные, сложенные по XOR с ключевой последовательностью RC4.</summary>
    /// <exception cref="ArgumentException">Ключ пуст.</exception>
    public static byte[] Apply(ReadOnlySpan<byte> key, ReadOnlySpan<byte> data)
    {
        if (key.IsEmpty)
        {
            throw new ArgumentException("Ключ RC4 не может быть пустым.", nameof(key));
        }

        Span<byte> table = stackalloc byte[TableSize];
        for (var index = 0; index < TableSize; index++)
        {
            table[index] = (byte)index;
        }

        // Первый шаг: таблица перемешивается ключом.
        byte second = 0;
        for (var index = 0; index < TableSize; index++)
        {
            second = unchecked((byte)(second + table[index] + key[index % key.Length]));
            (table[index], table[second]) = (table[second], table[index]);
        }

        // Второй шаг: на каждый байт данных вырабатывается один байт ключевой последовательности.
        var output = new byte[data.Length];
        byte first = 0;
        second = 0;
        for (var index = 0; index < data.Length; index++)
        {
            first = unchecked((byte)(first + 1));
            second = unchecked((byte)(second + table[first]));
            (table[first], table[second]) = (table[second], table[first]);
            output[index] = (byte)(data[index] ^ table[unchecked((byte)(table[first] + table[second]))]);
        }

        return output;
    }
}
