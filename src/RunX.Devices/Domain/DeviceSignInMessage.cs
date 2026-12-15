using System.Text;

namespace RunX.Devices.Domain;

/// <summary>
/// Сообщение, которое подписывает устройство при входе по ключу: UTF-8 строка
/// <see cref="Prefix"/>, затем байты вызова. Префикс отделяет подпись входа от других
/// подписей тем же ключом, а вызов делает каждую подпись уникальной.
/// </summary>
public static class DeviceSignInMessage
{
    /// <summary>Префикс сообщения в UTF-8. Версия в имени позволяет сменить формат, не смешивая подписи.</summary>
    public const string Prefix = "RunX-Device-SignIn-v1";

    private static readonly byte[] PrefixBytes = Encoding.UTF8.GetBytes(Prefix);

    /// <summary>Собирает сообщение из префикса и байтов вызова.</summary>
    public static byte[] Build(ReadOnlyMemory<byte> nonce)
    {
        if (nonce.Length != DeviceChallenge.NonceSize)
        {
            throw new ArgumentException($"Вызов состоит из {DeviceChallenge.NonceSize} байт.", nameof(nonce));
        }

        var message = new byte[PrefixBytes.Length + nonce.Length];
        PrefixBytes.AsSpan().CopyTo(message);
        nonce.Span.CopyTo(message.AsSpan(PrefixBytes.Length));
        return message;
    }
}
