using RunX.Protocol.Domain;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки профиля настроек NEX.
/// </summary>
public class SettingsTests
{
    [Fact]
    public void CreateSwitchProfile_ReturnsSwitchProfile()
    {
        var settings = NexSettings.CreateSwitchProfile(TestSupport.AccessKey, 40000);

        // Версия NEX и версия клиента.
        Assert.Equal(40000, settings.NexVersion);
        Assert.Equal(0, settings.ClientVersion);

        // Заголовки структур включены, PID занимает 8 байт.
        Assert.True(settings.StructHeader);
        Assert.Equal(8, settings.PidSize);

        // Ключ доступа и параметры PRUDP: версия 2 («Lite»), младшая версия 5.
        Assert.Equal(TestSupport.AccessKey, settings.AccessKey);
        Assert.Equal(2, settings.PrudpVersion);
        Assert.Equal(5, settings.PrudpMinorVersion);
        Assert.Equal(0, settings.SupportedFunctions);

        // Транспорт WebSocket без сжатия и шифрования.
        Assert.Equal(TransportKind.WebSocket, settings.Transport);
        Assert.Equal(CompressionKind.None, settings.Compression);
        Assert.Equal(EncryptionKind.None, settings.Encryption);

        // Таймауты и размеры.
        Assert.Equal(5, settings.ResendTimeout);
        Assert.Equal(0, settings.ResendLimit);
        Assert.Equal(5, settings.PingTimeout);
        Assert.Equal(1300, settings.FragmentSize);
        Assert.Equal(0, settings.MaxSubstreamId);

        // Параметры Kerberos.
        Assert.Equal(32, settings.KerberosKeySize);
        Assert.Equal(KeyDerivationKind.New, settings.KerberosKeyDerivation);
        Assert.Equal(1, settings.KerberosTicketVersion);
    }

    [Fact]
    public void CreateSwitchProfile_KeepsGivenVersionAndKey()
    {
        var settings = NexSettings.CreateSwitchProfile("own-profile-key", 30500);

        Assert.Equal(30500, settings.NexVersion);
        Assert.Equal("own-profile-key", settings.AccessKey);
    }

    [Fact]
    public void CreateSwitchProfile_NullKey_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => NexSettings.CreateSwitchProfile(null!, 40000));
    }
}
