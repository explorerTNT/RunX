namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Ключ подписи кодов привязки консоли: 32 случайных байта, общий ключ HMAC сервера.
/// Создаётся при запуске хоста и живёт до его остановки: коды привязки, выданные раньше
/// перезапуска, после него недействительны. Аккаунты RunX пока тоже хранятся в памяти
/// процесса, поэтому код не может пережить аккаунт, для которого выдан.
/// </summary>
public sealed class LinkCodeKey
{
    /// <summary>Длина ключа в байтах.</summary>
    public const int Length = 32;

    /// <summary>Создаёт ключ.</summary>
    /// <exception cref="ArgumentException">Длина ключа не равна <see cref="Length"/>.</exception>
    public LinkCodeKey(ReadOnlyMemory<byte> value)
    {
        if (value.Length != Length)
        {
            throw new ArgumentException($"Ключ подписи кодов привязки состоит из {Length} байт.", nameof(value));
        }

        Value = value;
    }

    /// <summary>Байты ключа.</summary>
    public ReadOnlyMemory<byte> Value { get; }
}
