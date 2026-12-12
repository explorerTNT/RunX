namespace RunX.Protocol.Domain;

/// <summary>
/// Разрезание исходящего сообщения на фрагменты DATA.
/// </summary>
/// <remarks>
/// Фрагменты нумеруются с единицы, а последний фрагмент всегда имеет номер ноль, поэтому
/// сообщение состоит не больше чем из 256 фрагментов. Сообщение длиннее этого предела
/// клиент не соберёт.
/// </remarks>
public static class OutgoingFragmenter
{
    /// <summary>Наибольшее число фрагментов в сообщении: номера 1-255 и завершающий ноль.</summary>
    public const int MaxFragments = 256;

    /// <summary>Размер фрагмента, когда он не задан в настройках.</summary>
    public const int DefaultFragmentSize = 1300;

    /// <summary>
    /// Разрезает данные на фрагменты. Короткое сообщение составляет один фрагмент с номером ноль.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Размер фрагмента вне диапазона от единицы до 65535 (поле длины PRUDP-Lite 16-битное).
    /// </exception>
    /// <exception cref="InvalidOperationException">Сообщение не помещается в 256 фрагментов.</exception>
    public static IReadOnlyList<(byte FragmentId, ReadOnlyMemory<byte> Chunk)> Split(
        ReadOnlyMemory<byte> data,
        int fragmentSize)
    {
        if (fragmentSize is < 1 or > ushort.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(fragmentSize), "Размер фрагмента должен быть от 1 до 65535.");
        }

        if (data.Length <= fragmentSize)
        {
            return new List<(byte, ReadOnlyMemory<byte>)> { (FragmentAssembler.LastFragment, data) };
        }

        var count = (data.Length + fragmentSize - 1) / fragmentSize;
        if (count > MaxFragments)
        {
            throw new InvalidOperationException(
                $"Сообщение занимает {data.Length} байт и не помещается в {MaxFragments} фрагментов по {fragmentSize} байт.");
        }

        var fragments = new List<(byte FragmentId, ReadOnlyMemory<byte> Chunk)>(count);
        for (var index = 0; index < count; index++)
        {
            var start = index * fragmentSize;
            var fragmentId = index == count - 1 ? FragmentAssembler.LastFragment : (byte)(index + 1);
            fragments.Add((fragmentId, data.Slice(start, Math.Min(fragmentSize, data.Length - start))));
        }

        return fragments;
    }
}
