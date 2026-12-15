namespace RunX.Devices.Domain;

/// <summary>
/// Открытый ключ устройства: байты кодировки SubjectPublicKeyInfo DER и результат проверки.
/// Домен ключ не разбира: кривую и размер проверяет адаптер <see cref="Ports.IDeviceKeyVerifier"/>
/// средствами стандартной библиотеки и передаёт заключение в фабрику. Принимается только
/// ECDSA на кривой P-256, другие алгоритмы и кривые отклоняются.
/// </summary>
/// <remarks>
/// Закрытый ключ устройства серверу не передаётся и здесь не хранится. Ключ сравнивается
/// по байтам, а один ключ означает одно устройство, поэтому адаптер принимает только
/// каноническую запись DER: иначе один и тот же ключ можно было бы записать разными байтами
/// и обойти уникальность.
/// </remarks>
public sealed class DevicePublicKey : IEquatable<DevicePublicKey>
{
    /// <summary>
    /// Максимальная длина записи в байтах: защита хранилища от чрезмерных данных.
    /// Ключ P-256 в кодировке SubjectPublicKeyInfo занимает 91 байт.
    /// </summary>
    public const int MaxSpkiLength = 512;

    private readonly byte[] _spki;

    private DevicePublicKey(byte[] spki, DeviceKeyCheck check)
    {
        _spki = spki;
        Check = check;
    }

    /// <summary>Байты SubjectPublicKeyInfo DER.</summary>
    public ReadOnlyMemory<byte> Spki => _spki;

    /// <summary>Заключение адаптера о ключе.</summary>
    public DeviceKeyCheck Check { get; }

    /// <summary>true, если адаптер подтвердил ECDSA P-256.</summary>
    public bool IsEcdsaP256 => Check == DeviceKeyCheck.EcdsaP256;

    /// <summary>
    /// Создаёт ключ из байтов и заключения адаптера. Байты копируются и должны быть
    /// непустыми и не длиннее <see cref="MaxSpkiLength"/>; заключение записывается в ключ.
    /// </summary>
    public static DevicePublicKey FromSpki(ReadOnlyMemory<byte> spki, DeviceKeyCheck check)
    {
        if (spki.Length is < 1 or > MaxSpkiLength)
        {
            throw new ArgumentException(
                $"Запись открытого ключа должна быть от 1 до {MaxSpkiLength} байт.",
                nameof(spki));
        }

        if (!Enum.IsDefined(check))
        {
            throw new ArgumentOutOfRangeException(nameof(check));
        }

        return new DevicePublicKey(spki.ToArray(), check);
    }

    /// <summary>
    /// Создаёт ключ из байтов, прочитанных из хранилища. Запись попадает в хранилище только
    /// через привязку, где ключ уже проверил адаптер, поэтому проверка здесь не повторяется,
    /// а заключение считается подтверждённым.
    /// </summary>
    public static DevicePublicKey FromStoredSpki(ReadOnlyMemory<byte> spki) =>
        FromSpki(spki, DeviceKeyCheck.EcdsaP256);

    /// <inheritdoc />
    public bool Equals(DevicePublicKey? other) =>
        other is not null
        && Check == other.Check
        && _spki.AsSpan().SequenceEqual(other._spki);

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as DevicePublicKey);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.AddBytes(_spki);
        hash.Add(Check);
        return hash.ToHashCode();
    }

    /// <summary>Не выводит байты: только заключение и длину записи.</summary>
    public override string ToString() =>
        $"<device public key {(IsEcdsaP256 ? "ecdsa-p256" : "unsupported")}, {_spki.Length} bytes>";
}
