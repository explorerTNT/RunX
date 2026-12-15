namespace RunX.Devices.Domain;

/// <summary>
/// Вызов для входа по ключу: идентификатор, устройство, 32 случайных байта и срок действия.
/// Вызов одноразовый: после первой попытки входа он гасится и повторно не принимается.
/// </summary>
/// <remarks>
/// Байты вызова не являются секретом: устройство получает их, чтобы подписать. Защиту
/// даёт подпись, одноразовость и короткий срок, поэтому <see cref="ToString"/> байты
/// всё равно не выводит: в журнал вызовы не попадают.
/// </remarks>
public sealed record DeviceChallenge
{
    /// <summary>Длина вызова в байтах.</summary>
    public const int NonceSize = 32;

    /// <summary>Создаёт вызов.</summary>
    public DeviceChallenge(
        ulong id,
        DeviceId deviceId,
        ReadOnlyMemory<byte> nonce,
        DateTimeOffset expiresAt,
        DateTimeOffset? consumedAt)
    {
        if (id == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(id), "Идентификатор вызова не задан.");
        }

        if (deviceId.IsNone)
        {
            throw new ArgumentException("Устройство вызова не задано.", nameof(deviceId));
        }

        if (nonce.Length != NonceSize)
        {
            throw new ArgumentException($"Вызов состоит из {NonceSize} байт.", nameof(nonce));
        }

        Id = id;
        DeviceId = deviceId;
        Nonce = nonce.ToArray();
        ExpiresAt = expiresAt;
        ConsumedAt = consumedAt;
    }

    /// <summary>Идентификатор вызова. Случайный, выдаётся генератором, устройству возвращается вместе с байтами.</summary>
    public ulong Id { get; }

    /// <summary>Устройство, для которого выдан вызов.</summary>
    public DeviceId DeviceId { get; }

    /// <summary>Байты вызова, которые устройство подписывает вместе с префиксом сообщения.</summary>
    public ReadOnlyMemory<byte> Nonce { get; }

    /// <summary>Срок действия в UTC. Вызов недействителен начиная с этого момента.</summary>
    public DateTimeOffset ExpiresAt { get; }

    /// <summary>Время погашения в UTC или null, если вызов ещё не использован.</summary>
    public DateTimeOffset? ConsumedAt { get; }

    /// <summary>Вызов погашен: использован попыткой входа.</summary>
    public bool IsConsumed => ConsumedAt is not null;

    /// <summary>Срок действия истёк к моменту <paramref name="now"/>.</summary>
    public bool IsExpiredAt(DateTimeOffset now) => now >= ExpiresAt;

    /// <summary>Возвращает вызов, погашенный в момент <paramref name="consumedAt"/>. Повторное погашение ничего не меняет.</summary>
    public DeviceChallenge Consume(DateTimeOffset consumedAt) =>
        IsConsumed ? this : new DeviceChallenge(Id, DeviceId, Nonce, ExpiresAt, consumedAt);

    /// <summary>Вызовы равны, если совпадают все поля, а байты вызова совпадают по содержимому, а не по массиву.</summary>
    public bool Equals(DeviceChallenge? other) =>
        other is not null
        && Id == other.Id
        && DeviceId == other.DeviceId
        && ExpiresAt.Equals(other.ExpiresAt)
        && ConsumedAt.Equals(other.ConsumedAt)
        && Nonce.Span.SequenceEqual(other.Nonce.Span);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Id);
        hash.Add(DeviceId);
        hash.AddBytes(Nonce.Span);
        hash.Add(ExpiresAt);
        hash.Add(ConsumedAt);
        return hash.ToHashCode();
    }

    /// <summary>Не выводит байты вызова.</summary>
    public override string ToString() =>
        $"DeviceChallenge {{ Id = {Id}, DeviceId = {DeviceId}, ExpiresAt = {ExpiresAt:O}, Consumed = {IsConsumed} }}";
}
