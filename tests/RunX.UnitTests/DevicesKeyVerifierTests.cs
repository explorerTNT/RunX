using System.Formats.Asn1;
using System.Security.Cryptography;
using RunX.Devices.Adapters;
using RunX.Devices.Domain;
using RunX.UnitTests.Support.Devices;

namespace RunX.UnitTests;

/// <summary>
/// Адаптер проверки ключа и подписи: принимается только ECDSA P-256 в канонической записи
/// SubjectPublicKeyInfo DER; подпись проверяется только в DER и только по данным вызова.
/// </summary>
public class DevicesKeyVerifierTests
{
    private static readonly EcdsaDeviceKeyVerifier Verifier = new();

    [Fact]
    public void Check_AcceptsP256Spki()
    {
        using var key = DeviceTestKey.CreateP256();

        Assert.Equal(DeviceKeyCheck.EcdsaP256, Verifier.Check(key.PublicKeySpki));
        Assert.Equal(91, key.PublicKeySpki.Length);
    }

    [Theory]
    [InlineData("nistP384")]
    [InlineData("nistP521")]
    public void Check_RejectsOtherCurves(string curveName)
    {
        using var key = DeviceTestKey.Create(ECCurve.CreateFromFriendlyName(curveName));

        Assert.Equal(DeviceKeyCheck.Unsupported, Verifier.Check(key.PublicKeySpki));
    }

    [Fact]
    public void Check_RejectsRsa()
    {
        using var rsa = RSA.Create(2048);

        Assert.Equal(DeviceKeyCheck.Unsupported, Verifier.Check(rsa.ExportSubjectPublicKeyInfo()));
    }

    [Fact]
    public void Check_RejectsMalformedInput()
    {
        using var key = DeviceTestKey.CreateP256();
        var spki = key.PublicKeySpki;

        Assert.Equal(DeviceKeyCheck.Unsupported, Verifier.Check(ReadOnlyMemory<byte>.Empty));
        Assert.Equal(DeviceKeyCheck.Unsupported, Verifier.Check(new byte[DevicePublicKey.MaxSpkiLength + 1]));
        Assert.Equal(DeviceKeyCheck.Unsupported, Verifier.Check(new byte[DevicePublicKey.MaxSpkiLength]));
        Assert.Equal(DeviceKeyCheck.Unsupported, Verifier.Check(spki[..^1]));
        byte[] trailing = [.. spki, 0];
        byte[] fakeSequence = [0x30, 0x59, .. new byte[89]];
        Assert.Equal(DeviceKeyCheck.Unsupported, Verifier.Check(trailing));
        Assert.Equal(DeviceKeyCheck.Unsupported, Verifier.Check(fakeSequence));
    }

    [Fact]
    public void Check_RejectsCompressedPointEncodingOfP256Key()
    {
        using var key = DeviceTestKey.CreateP256();
        using var ecdsa = ECDsa.Create();
        ecdsa.ImportSubjectPublicKeyInfo(key.PublicKeySpki, out _);

        // Тот же ключ в записи со сжатой точкой: ключ тот же, байты другие, поэтому запись не каноническая.
        var compressed = BuildSpki(BuildCompressedPoint(ecdsa.ExportParameters(false)), "1.2.840.10045.3.1.7");

        Assert.Equal(DeviceKeyCheck.Unsupported, Verifier.Check(compressed));
    }

    [Fact]
    public void Verify_AcceptsValidDerSignature()
    {
        using var key = DeviceTestKey.CreateP256();
        var accepted = DevicePublicKey.FromSpki(key.PublicKeySpki, Verifier.Check(key.PublicKeySpki));
        var data = "RunX-Device-SignIn-v1"u8.ToArray();

        Assert.True(Verifier.Verify(accepted, data, key.Sign(data)));
    }

    [Fact]
    public void Verify_RejectsSignatureOfOtherKeyOrData()
    {
        using var key = DeviceTestKey.CreateP256();
        using var other = DeviceTestKey.CreateP256();
        var accepted = DevicePublicKey.FromSpki(key.PublicKeySpki, DeviceKeyCheck.EcdsaP256);
        var data = "RunX-Device-SignIn-v1"u8.ToArray();

        Assert.False(Verifier.Verify(accepted, data, other.Sign(data)));
        Assert.False(Verifier.Verify(accepted, data, key.Sign("RunX-Device-SignIn-v2"u8.ToArray())));
        Assert.False(Verifier.Verify(accepted, data, key.Sign([.. data, 0])));
    }

    [Fact]
    public void Verify_RejectsMalformedSignature()
    {
        using var key = DeviceTestKey.CreateP256();
        var accepted = DevicePublicKey.FromSpki(key.PublicKeySpki, DeviceKeyCheck.EcdsaP256);
        var data = "RunX-Device-SignIn-v1"u8.ToArray();
        var signature = key.Sign(data);
        signature[^1] ^= 0xFF;

        Assert.False(Verifier.Verify(accepted, data, signature));
        Assert.False(Verifier.Verify(accepted, data, ReadOnlySpan<byte>.Empty));
        Assert.False(Verifier.Verify(accepted, data, new byte[EcdsaDeviceKeyVerifier.MaxSignatureLength + 1]));
        Assert.False(Verifier.Verify(accepted, data, new byte[64]));
    }

    [Fact]
    public void Verify_RejectsIeeeP1363SignatureFormat()
    {
        using var key = DeviceTestKey.CreateP256();
        var accepted = DevicePublicKey.FromSpki(key.PublicKeySpki, DeviceKeyCheck.EcdsaP256);
        var data = "RunX-Device-SignIn-v1"u8.ToArray();

        var ieee = key.Sign(data, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);

        Assert.Equal(64, ieee.Length);
        Assert.False(Verifier.Verify(accepted, data, ieee));
    }

    [Fact]
    public void Verify_WorksWithStoredKey()
    {
        using var key = DeviceTestKey.CreateP256();
        var stored = DevicePublicKey.FromStoredSpki(key.PublicKeySpki);
        var data = "RunX-Device-SignIn-v1"u8.ToArray();

        Assert.True(Verifier.Verify(stored, data, key.Sign(data)));
    }

    [Fact]
    public void Verify_RejectsKeyNotConfirmedByCheck()
    {
        using var key = DeviceTestKey.CreateP256();
        var data = "RunX-Device-SignIn-v1"u8.ToArray();

        // Байты верного ключа, но заключение адаптера не подтверждено: такой ключ не проверяет подписи.
        var unconfirmed = DevicePublicKey.FromSpki(key.PublicKeySpki, DeviceKeyCheck.Unsupported);

        Assert.False(Verifier.Verify(unconfirmed, data, key.Sign(data)));
    }

    [Fact]
    public void Verify_NullKey_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => Verifier.Verify(null!, [], []));
    }

    // SubjectPublicKeyInfo с именованной кривой: единственная запись, которую принимает модуль.
    private static byte[] BuildSpki(byte[] point, string curveOid)
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSequence())
        {
            using (writer.PushSequence())
            {
                writer.WriteObjectIdentifier("1.2.840.10045.2.1");
                writer.WriteObjectIdentifier(curveOid);
            }

            writer.WriteBitString(point);
        }

        return writer.Encode();
    }

    // Сжатая точка EC: 02 или 03 в зависимости от чётности Y, затем X.
    private static byte[] BuildCompressedPoint(ECParameters parameters)
    {
        var point = new byte[33];
        point[0] = (byte)((parameters.Q.Y![^1] & 1) == 0 ? 0x02 : 0x03);
        parameters.Q.X!.CopyTo(point, 1);
        return point;
    }
}
