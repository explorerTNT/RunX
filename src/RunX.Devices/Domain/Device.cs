using RunX.Identity.Domain;

namespace RunX.Devices.Domain;

/// <summary>
/// Устройство RunX: идентификатор, владелец, открытый ключ, необязательная метка, время
/// создания, время последней активности и время отзыва. Неизменяемый: отзыв и обновление
/// активности создают новую запись. Закрытый ключ устройства серверу не передаётся.
/// </summary>
public sealed record Device
{
    /// <summary>Создаёт запись устройства.</summary>
    public Device(
        DeviceId id,
        AccountId ownerId,
        DevicePublicKey publicKey,
        DeviceLabel label,
        DateTimeOffset createdAt,
        DateTimeOffset lastActivityAt,
        DateTimeOffset? revokedAt)
    {
        if (id.IsNone)
        {
            throw new ArgumentException("Идентификатор устройства не задан.", nameof(id));
        }

        if (ownerId.IsNone)
        {
            throw new ArgumentException("Владелец устройства не задан.", nameof(ownerId));
        }

        // Устройство существует только с ключом, который подтвердил адаптер: запись с непроверенным ключом не создаётся.
        ArgumentNullException.ThrowIfNull(publicKey);
        if (!publicKey.IsEcdsaP256)
        {
            throw new ArgumentException("Открытый ключ устройства не прошёл проверку.", nameof(publicKey));
        }

        if (lastActivityAt < createdAt)
        {
            throw new ArgumentException("Время активности не может быть раньше времени создания.", nameof(lastActivityAt));
        }

        if (revokedAt is { } revoked && revoked < createdAt)
        {
            throw new ArgumentException("Время отзыва не может быть раньше времени создания.", nameof(revokedAt));
        }

        Id = id;
        OwnerId = ownerId;
        PublicKey = publicKey;
        Label = label;
        CreatedAt = createdAt;
        LastActivityAt = lastActivityAt;
        RevokedAt = revokedAt;
    }

    /// <summary>Идентификатор устройства. Случайный, выдаётся генератором.</summary>
    public DeviceId Id { get; }

    /// <summary>Аккаунт-владелец устройства.</summary>
    public AccountId OwnerId { get; }

    /// <summary>Открытый ключ устройства: ECDSA P-256, SubjectPublicKeyInfo DER. Уникален во всей системе.</summary>
    public DevicePublicKey PublicKey { get; }

    /// <summary>Метка для показа. Пустая, если владелец её не задал.</summary>
    public DeviceLabel Label { get; }

    /// <summary>Время привязки в UTC.</summary>
    public DateTimeOffset CreatedAt { get; }

    /// <summary>Время последнего успешного входа по ключу в UTC.</summary>
    public DateTimeOffset LastActivityAt { get; }

    /// <summary>Время отзыва в UTC или null, если устройство не отозвано. Отзыв окончательный.</summary>
    public DateTimeOffset? RevokedAt { get; }

    /// <summary>Устройство отозвано: вход по ключу и новая привязка с этим ключом невозможны.</summary>
    public bool IsRevoked => RevokedAt is not null;

    /// <summary>Создаёт новое действующее устройство. Время активности равно времени привязки.</summary>
    public static Device Create(
        DeviceId id,
        AccountId ownerId,
        DevicePublicKey publicKey,
        DeviceLabel label,
        DateTimeOffset now) =>
        new(id, ownerId, publicKey, label, now, now, null);

    /// <summary>Возвращает устройство, отозванное в момент <paramref name="revokedAt"/>. Повторный отзыв ничего не меняет.</summary>
    public Device Revoke(DateTimeOffset revokedAt) =>
        IsRevoked ? this : new Device(Id, OwnerId, PublicKey, Label, CreatedAt, LastActivityAt, revokedAt);

    /// <summary>
    /// Возвращает устройство с обновлённым временем активности. Время не движется назад,
    /// а отозванное устройство не обновляется.
    /// </summary>
    public Device Touch(DateTimeOffset lastActivityAt) =>
        IsRevoked || lastActivityAt <= LastActivityAt
            ? this
            : new Device(Id, OwnerId, PublicKey, Label, CreatedAt, lastActivityAt, null);

    /// <summary>Не выводит ключ: только идентификаторы, метку и времена.</summary>
    public override string ToString() =>
        $"Device {{ Id = {Id}, OwnerId = {OwnerId}, Label = {Label.Value}, CreatedAt = {CreatedAt:O}, " +
        $"LastActivityAt = {LastActivityAt:O}, RevokedAt = {RevokedAt:O} }}";
}
