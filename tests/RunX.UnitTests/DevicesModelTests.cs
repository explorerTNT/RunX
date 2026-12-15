using RunX.Devices.Domain;
using RunX.Identity.Domain;
using RunX.Identity.Ports;
using RunX.UnitTests.Support.Identity;

namespace RunX.UnitTests;

/// <summary>
/// Модель Devices: идентификатор, открытый ключ (байты и заключение адаптера), устройство
/// (создание, отзыв, активность, равенство по значению), вызов (срок, погашение) и
/// сообщение входа.
/// </summary>
public class DevicesModelTests
{
    private static readonly AccountId Owner = new(7);

    private static DevicePublicKey AcceptedKey() =>
        DevicePublicKey.FromSpki(Enumerable.Repeat((byte)0x11, 91).ToArray(), DeviceKeyCheck.EcdsaP256);

    [Fact]
    public void DeviceId_NoneIsZeroAndToStringIsHex()
    {
        Assert.True(DeviceId.None.IsNone);
        Assert.False(new DeviceId(1).IsNone);
        Assert.Equal("00000000000000ff", new DeviceId(255).ToString());
        Assert.Equal(new DeviceId(5), new DeviceId(5));
    }

    [Fact]
    public void DeviceKeyCheck_UnsupportedIsDefault()
    {
        Assert.Equal(DeviceKeyCheck.Unsupported, default(DeviceKeyCheck));
        Assert.Equal(0, (int)DeviceKeyCheck.Unsupported);
        Assert.Equal(1, (int)DeviceKeyCheck.EcdsaP256);
    }

    [Fact]
    public void DevicePublicKey_FromSpki_CopiesBytesAndStoresCheck()
    {
        var bytes = new byte[] { 1, 2, 3 };

        var key = DevicePublicKey.FromSpki(bytes, DeviceKeyCheck.EcdsaP256);
        bytes[0] = 9;

        Assert.Equal(new byte[] { 1, 2, 3 }, key.Spki.ToArray());
        Assert.Equal(DeviceKeyCheck.EcdsaP256, key.Check);
        Assert.True(key.IsEcdsaP256);
        Assert.False(DevicePublicKey.FromSpki(new byte[] { 1 }, DeviceKeyCheck.Unsupported).IsEcdsaP256);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(DevicePublicKey.MaxSpkiLength + 1)]
    public void DevicePublicKey_FromSpki_InvalidLength_Throws(int length)
    {
        Assert.Throws<ArgumentException>(() => DevicePublicKey.FromSpki(new byte[length], DeviceKeyCheck.EcdsaP256));
    }

    [Fact]
    public void DevicePublicKey_FromSpki_UndefinedCheck_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DevicePublicKey.FromSpki(new byte[] { 1 }, (DeviceKeyCheck)99));
    }

    [Fact]
    public void DevicePublicKey_Equality_IsByBytesAndCheck()
    {
        var first = DevicePublicKey.FromSpki(new byte[] { 1, 2 }, DeviceKeyCheck.EcdsaP256);
        var same = DevicePublicKey.FromSpki(new byte[] { 1, 2 }, DeviceKeyCheck.EcdsaP256);
        var other = DevicePublicKey.FromSpki(new byte[] { 1, 3 }, DeviceKeyCheck.EcdsaP256);
        var unsupported = DevicePublicKey.FromSpki(new byte[] { 1, 2 }, DeviceKeyCheck.Unsupported);

        Assert.Equal(first, same);
        Assert.Equal(first.GetHashCode(), same.GetHashCode());
        Assert.NotEqual(first, other);
        Assert.NotEqual(first, unsupported);
        Assert.False(first.Equals(null));
    }

    [Fact]
    public void DevicePublicKey_FromStoredSpki_IsAccepted()
    {
        var stored = DevicePublicKey.FromStoredSpki(new byte[91]);

        Assert.True(stored.IsEcdsaP256);
        Assert.Equal(DeviceKeyCheck.EcdsaP256, stored.Check);
    }

    [Fact]
    public void DevicePublicKey_MaxLengthCoversAllEcdsaCurves()
    {
        // P-256: 91 байт, P-384: 120, P-521: 166: запас нужен только для отклонения больших записей.
        Assert.True(DevicePublicKey.MaxSpkiLength >= 166);
    }

    [Fact]
    public void DevicePublicKey_ToString_HidesBytes()
    {
        var key = DevicePublicKey.FromSpki(new byte[] { 0xAB, 0xCD, 0xEF }, DeviceKeyCheck.EcdsaP256);

        Assert.Equal("<device public key ecdsa-p256, 3 bytes>", key.ToString());
        Assert.DoesNotContain("abcdef", key.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Device_Create_SetsFieldsAndIsActive()
    {
        var now = ManualIdentityClock.Start;
        var key = AcceptedKey();

        var device = Device.Create(new DeviceId(1), Owner, key, DeviceLabel.Create("TV"), now);

        Assert.Equal(new DeviceId(1), device.Id);
        Assert.Equal(Owner, device.OwnerId);
        Assert.Equal(key, device.PublicKey);
        Assert.Equal("TV", device.Label.Value);
        Assert.Equal(now, device.CreatedAt);
        Assert.Equal(now, device.LastActivityAt);
        Assert.Null(device.RevokedAt);
        Assert.False(device.IsRevoked);
        Assert.Contains("TV", device.ToString());
        Assert.DoesNotContain("ecdsa", device.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Device_Revoke_IsIdempotentAndKeepsActivity()
    {
        var now = ManualIdentityClock.Start;
        var device = Device.Create(new DeviceId(1), Owner, AcceptedKey(), DeviceLabel.Create("TV"), now);

        var revoked = device.Revoke(now.AddMinutes(5));

        Assert.True(revoked.IsRevoked);
        Assert.Equal(now.AddMinutes(5), revoked.RevokedAt);
        Assert.Same(revoked, revoked.Revoke(now.AddMinutes(9)));
        Assert.Equal(device.LastActivityAt, revoked.LastActivityAt);
    }

    [Fact]
    public void Device_Touch_NeverMovesBackAndSkipsRevoked()
    {
        var now = ManualIdentityClock.Start;
        var device = Device.Create(new DeviceId(1), Owner, AcceptedKey(), default, now);

        var touched = device.Touch(now.AddHours(1));
        Assert.Equal(now.AddHours(1), touched.LastActivityAt);
        Assert.Same(touched, touched.Touch(now.AddHours(1)));
        Assert.Same(touched, touched.Touch(now.AddMinutes(30)));
        var revoked = touched.Revoke(now);
        Assert.Same(revoked, revoked.Touch(now.AddHours(2)));
        Assert.Equal(now.AddHours(1), revoked.LastActivityAt);
    }

    [Fact]
    public void Device_Equality_IsByValue()
    {
        var now = ManualIdentityClock.Start;
        var key = DevicePublicKey.FromSpki(new byte[] { 1, 2 }, DeviceKeyCheck.EcdsaP256);

        var first = Device.Create(new DeviceId(1), Owner, key, DeviceLabel.Create("TV"), now);
        var same = Device.Create(new DeviceId(1), Owner, DevicePublicKey.FromSpki(new byte[] { 1, 2 }, DeviceKeyCheck.EcdsaP256), DeviceLabel.Create("TV"), now);

        Assert.Equal(first, same);
        Assert.Equal(first.GetHashCode(), same.GetHashCode());
        Assert.NotEqual(first, same.Touch(now.AddMinutes(1)));
        Assert.NotEqual(first, Device.Create(new DeviceId(1), Owner, first.PublicKey, DeviceLabel.Create("TV2"), now));
    }

    [Fact]
    public void Device_Constructor_RejectsInvalidState()
    {
        var now = ManualIdentityClock.Start;
        var id = new DeviceId(1);
        var key = AcceptedKey();
        var unsupported = DevicePublicKey.FromSpki(new byte[] { 1 }, DeviceKeyCheck.Unsupported);

        Assert.Throws<ArgumentException>(() => Device.Create(DeviceId.None, Owner, key, default, now));
        Assert.Throws<ArgumentException>(() => Device.Create(id, AccountId.None, key, default, now));
        Assert.Throws<ArgumentException>(() => Device.Create(id, Owner, unsupported, default, now));
        Assert.Throws<ArgumentNullException>(() => new Device(id, Owner, null!, default, now, now, null));
        Assert.Throws<ArgumentException>(() => new Device(id, Owner, key, default, now, now.AddSeconds(-1), null));
        Assert.Throws<ArgumentException>(() => new Device(id, Owner, key, default, now, now, now.AddSeconds(-1)));
    }

    [Fact]
    public void DeviceChallenge_ExpiryAndConsumption()
    {
        var now = ManualIdentityClock.Start;
        var nonce = new byte[DeviceChallenge.NonceSize];
        var challenge = new DeviceChallenge(5, new DeviceId(1), nonce, now.AddMinutes(2), null);
        nonce[0] = 9;

        Assert.Equal(32, DeviceChallenge.NonceSize);
        Assert.Equal(new byte[32], challenge.Nonce.ToArray());
        Assert.False(challenge.IsConsumed);
        Assert.False(challenge.IsExpiredAt(now.AddMinutes(2).AddTicks(-1)));
        Assert.True(challenge.IsExpiredAt(now.AddMinutes(2)));

        var consumed = challenge.Consume(now.AddMinutes(1));
        Assert.True(consumed.IsConsumed);
        Assert.Equal(now.AddMinutes(1), consumed.ConsumedAt);
        Assert.Same(consumed, consumed.Consume(now.AddMinutes(1.5)));
        Assert.False(challenge.IsConsumed);
    }

    [Fact]
    public void DeviceChallenge_Constructor_RejectsInvalidState()
    {
        var now = ManualIdentityClock.Start;

        Assert.Throws<ArgumentOutOfRangeException>(() => new DeviceChallenge(0, new DeviceId(1), new byte[32], now, null));
        Assert.Throws<ArgumentException>(() => new DeviceChallenge(1, DeviceId.None, new byte[32], now, null));
        Assert.Throws<ArgumentException>(() => new DeviceChallenge(1, new DeviceId(1), new byte[31], now, null));
    }

    [Fact]
    public void DeviceChallenge_Equality_IsByValueIncludingNonceBytes()
    {
        var now = ManualIdentityClock.Start;
        var first = new DeviceChallenge(5, new DeviceId(1), Enumerable.Repeat((byte)7, 32).ToArray(), now, null);
        var same = new DeviceChallenge(5, new DeviceId(1), Enumerable.Repeat((byte)7, 32).ToArray(), now, null);

        Assert.Equal(first, same);
        Assert.Equal(first.GetHashCode(), same.GetHashCode());
        Assert.NotEqual(first, same.Consume(now));
        Assert.NotEqual(first, new DeviceChallenge(5, new DeviceId(1), Enumerable.Repeat((byte)8, 32).ToArray(), now, null));
        Assert.False(first.Equals(null));
    }

    [Fact]
    public void DeviceChallenge_ToString_HidesNonce()
    {
        var challenge = new DeviceChallenge(5, new DeviceId(1), Enumerable.Repeat((byte)0xAB, 32).ToArray(), ManualIdentityClock.Start, null);

        Assert.Equal($"DeviceChallenge {{ Id = 5, DeviceId = 0000000000000001, ExpiresAt = {ManualIdentityClock.Start:O}, Consumed = False }}", challenge.ToString());
        Assert.DoesNotContain("abab", challenge.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DeviceSignInMessage_IsPrefixThenNonce()
    {
        var nonce = Enumerable.Range(0, 32).Select(value => (byte)value).ToArray();
        var prefix = "RunX-Device-SignIn-v1"u8.ToArray();

        var message = DeviceSignInMessage.Build(nonce);

        Assert.Equal(21, prefix.Length);
        Assert.Equal(prefix, message.Take(prefix.Length).ToArray());
        Assert.Equal(nonce, message.Skip(prefix.Length).ToArray());
        Assert.Equal(prefix.Length + DeviceChallenge.NonceSize, message.Length);
        Assert.Throws<ArgumentException>(() => DeviceSignInMessage.Build(new byte[16]));
    }

    [Fact]
    public void DeviceSignInResult_ToString_HidesToken()
    {
        var device = Device.Create(new DeviceId(1), Owner, AcceptedKey(), default, ManualIdentityClock.Start);
        var session = new IssuedSession(42, Owner, SessionKind.Device, ManualIdentityClock.Start.AddDays(30), "d.secret-token-value");

        var text = new DeviceSignInResult(device, session).ToString();

        Assert.Contains("SessionId = 42", text);
        Assert.DoesNotContain("secret", text, StringComparison.OrdinalIgnoreCase);
    }
}
