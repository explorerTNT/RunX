using System.Buffers.Text;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Вызов dauth: 35 случайных байт вызова и 16 случайных байт данных, срок действия одна минута.
/// Консоль получает оба значения в base64url без дополнения и присылает вызов обратно в запросе
/// токена.
/// </summary>
/// <remarks>
/// Поле <c>mac</c> запроса токена RunX не проверяет: для него нужны ключи консоли. Вызов
/// поэтому подтверждает только то, что консоль недавно получила его от этого сервера.
/// Байты в журнал не пишутся, <see cref="ToString"/> их не выводит.
/// </remarks>
public sealed record DauthChallenge
{
    /// <summary>Длина вызова в байтах.</summary>
    public const int ChallengeSize = 35;

    /// <summary>Длина данных вызова в байтах.</summary>
    public const int DataSize = 16;

    /// <summary>Срок действия вызова.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(1);

    /// <summary>Создаёт вызов.</summary>
    public DauthChallenge(ReadOnlyMemory<byte> nonce, ReadOnlyMemory<byte> data, DateTimeOffset expiresAt)
    {
        if (nonce.Length != ChallengeSize)
        {
            throw new ArgumentException($"Вызов состоит из {ChallengeSize} байт.", nameof(nonce));
        }

        if (data.Length != DataSize)
        {
            throw new ArgumentException($"Данные вызова состоят из {DataSize} байт.", nameof(data));
        }

        Nonce = nonce.ToArray();
        Data = data.ToArray();
        ExpiresAt = expiresAt;
        Encoded = Base64Url.EncodeToString(Nonce.Span);
        EncodedData = Base64Url.EncodeToString(Data.Span);
    }

    /// <summary>Байты вызова.</summary>
    public ReadOnlyMemory<byte> Nonce { get; }

    /// <summary>Байты данных вызова.</summary>
    public ReadOnlyMemory<byte> Data { get; }

    /// <summary>Срок действия в UTC. Вызов недействителен начиная с этого момента.</summary>
    public DateTimeOffset ExpiresAt { get; }

    /// <summary>Вызов в base64url без дополнения: уходит консоли и приходит от неё обратно.</summary>
    public string Encoded { get; }

    /// <summary>Данные вызова в base64url без дополнения.</summary>
    public string EncodedData { get; }

    /// <summary>Срок действия истёк к моменту <paramref name="now"/>.</summary>
    public bool IsExpiredAt(DateTimeOffset now) => now >= ExpiresAt;

    /// <summary>Вызовы равны, если совпадают все поля, а байты совпадают по содержимому.</summary>
    public bool Equals(DauthChallenge? other) =>
        other is not null
        && ExpiresAt.Equals(other.ExpiresAt)
        && Encoded.Equals(other.Encoded, StringComparison.Ordinal)
        && EncodedData.Equals(other.EncodedData, StringComparison.Ordinal);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(ExpiresAt, Encoded, EncodedData);

    /// <summary>Не выводит байты вызова.</summary>
    public override string ToString() => $"DauthChallenge {{ ExpiresAt = {ExpiresAt:O} }}";
}
