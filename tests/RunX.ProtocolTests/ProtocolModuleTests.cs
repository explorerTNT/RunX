using System.Buffers.Binary;
using RunX.Protocol;
using RunX.Protocol.Adapters;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;
using RunX.ProtocolTests.TestDoubles;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки фабрики конфигурации: ядро собирается с адаптерами по умолчанию,
/// а адаптеры заменяются через порты без правки ядра.
/// </summary>
public class ProtocolModuleTests
{
    [Fact]
    public void CreateServices_ReturnsAllPortsBehindInterfaces()
    {
        var settings = TestSupport.SwitchSettings;
        var services = ProtocolModule.CreateServices(settings);

        Assert.Same(settings, services.Settings);
        Assert.NotNull(services.Streams);
        Assert.NotNull(services.PacketEncoder);
        Assert.NotNull(services.PacketDecoder);
        Assert.NotNull(services.RmcEncoder);
        Assert.NotNull(services.RmcDecoder);
        Assert.NotNull(services.ConnectionSignatures);
        Assert.NotNull(services.PacketSignatures);
        Assert.NotNull(services.SecureRandom);
        Assert.NotNull(services.Kerberos);
    }

    [Fact]
    public void CreateServices_NullSettings_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => ProtocolModule.CreateServices(null!));
    }

    [Fact]
    public void Streams_ProduceWorkingReaderAndWriter()
    {
        var services = TestSupport.Services;
        var writer = services.Streams.CreateWriter(services.Settings);

        writer.WriteString("ok");

        var reader = services.Streams.CreateReader(writer.Bytes, services.Settings);
        Assert.Equal("ok", reader.ReadString());
        Assert.False(reader.HasError);
    }

    [Fact]
    public void PacketCodec_RoundTripsThroughInterfaces()
    {
        var services = TestSupport.Services;
        var packet = PrudpTestData.PingAck();
        packet.Payload = TestSupport.Bytes(0x7E);

        var result = services.PacketDecoder.DecodePackets(services.PacketEncoder.Encode(packet));

        var decoded = Assert.Single(result.Packets);
        Assert.Equal(packet.Type, decoded.Type);
        Assert.Equal(packet.Flags, decoded.Flags);
        Assert.Equal(packet.PacketId, decoded.PacketId);
        Assert.Equal(packet.Payload, decoded.Payload);
        Assert.Null(result.Error);
    }

    [Fact]
    public void RmcCodec_RoundTripsThroughInterfaces()
    {
        var services = TestSupport.Services;
        var body = services.Streams.CreateWriter(services.Settings);
        body.WriteString("тело");
        var message = RmcMessage.CreateSuccess(services.Settings, ProtocolIds.Utility, 1, 1, body.Bytes);

        var parsed = services.RmcDecoder.Parse(services.Settings, services.RmcEncoder.Encode(message));

        Assert.Null(parsed.Error);
        Assert.Equal(message.Protocol, parsed.Message!.Protocol);
        Assert.Equal(message.Method, parsed.Message.Method);
        Assert.Equal(message.CallId, parsed.Message.CallId);
        Assert.Equal("тело", services.Streams.CreateReader(parsed.Message.Body, services.Settings).ReadString());
    }

    [Fact]
    public void RmcCodec_UsesSettingsOfStreamFactory()
    {
        // Другой профиль: PID размером 4 байта. Тело собирается и разбирается потоками этого профиля.
        var services = TestSupport.CreateServices(TestSupport.CreateFlatSettings(pidSize: 4));
        var body = services.Streams.CreateWriter(services.Settings);
        body.WritePid(0x12345678);
        var request = RmcMessage.CreateRequest(services.Settings, 0x21, 1, 1, body.Bytes);

        var parsed = services.RmcDecoder.Parse(services.Settings, services.RmcEncoder.Encode(request));

        var encoded = services.RmcEncoder.Encode(request);

        // 1 байт протокола + 4 байта номера вызова + 4 байта номера метода + 4 байта PID = 13.
        Assert.Equal(13u, BinaryPrimitives.ReadUInt32LittleEndian(encoded));
        Assert.Equal(0xA1, encoded[4]); // номер протокола 0x21 со старшим битом запроса 0x80
        Assert.Equal(TestSupport.Bytes(0x78, 0x56, 0x34, 0x12), encoded[13..]);
        Assert.Equal(0x12345678ul, services.Streams.CreateReader(parsed.Message!.Body, services.Settings).ReadPid());
    }

    [Fact]
    public void CustomPacketEncoder_ReplacesDefaultWithoutChangingCore()
    {
        var services = TestSupport.Services;
        var custom = new ProtocolServices(
            services.Settings,
            services.Streams,
            new MarkerPacketEncoder(),
            services.PacketDecoder,
            services.RmcEncoder,
            services.RmcDecoder,
            services.ConnectionSignatures,
            services.PacketSignatures,
            services.SecureRandom,
            services.Kerberos);

        // Кодировщик заменён: потребитель работает через тот же интерфейс.
        Assert.Equal(MarkerPacketEncoder.Marker, custom.PacketEncoder.Encode(new PrudpPacket()));

        // Остальные сервисы набора работают как прежде.
        Assert.Single(custom.PacketDecoder.DecodePackets(services.PacketEncoder.Encode(new PrudpPacket())).Packets);
    }

    [Fact]
    public void CustomStreamFactory_ReplacesSerializationForRmcCodec()
    {
        // Кодек RMC принимает любую фабрику потоков: обёртка добавляет байт-префикс каждому писателю.
        var services = TestSupport.Services;
        IRmcEncoder encoder = new RmcCodec(new PrefixingStreamFactory(services.Streams, 0xEE));
        var message = RmcMessage.CreateRequest(services.Settings, 0x11, 1, 1, ReadOnlyMemory<byte>.Empty);

        var encoded = encoder.Encode(message);

        // Запрос без тела занимает 9 байт, префикс добавляет ещё один: длина 10, и первым идёт 0xEE.
        Assert.Equal(10u, BinaryPrimitives.ReadUInt32LittleEndian(encoded));
        Assert.Equal(0xEE, encoded[4]);
        Assert.Equal(0x91, encoded[5]);
    }

    [Fact]
    public void Constructor_NullService_Throws()
    {
        var services = TestSupport.Services;

        Assert.Throws<ArgumentNullException>(
            () => new ProtocolServices(
                services.Settings, services.Streams, null!, services.PacketDecoder, services.RmcEncoder,
                services.RmcDecoder, services.ConnectionSignatures, services.PacketSignatures, services.SecureRandom,
                services.Kerberos));

        Assert.Throws<ArgumentNullException>(
            () => new ProtocolServices(
                services.Settings, services.Streams, services.PacketEncoder, services.PacketDecoder, services.RmcEncoder,
                services.RmcDecoder, services.ConnectionSignatures, services.PacketSignatures, null!, services.Kerberos));

        Assert.Throws<ArgumentNullException>(
            () => new ProtocolServices(
                services.Settings, services.Streams, services.PacketEncoder, services.PacketDecoder, services.RmcEncoder,
                services.RmcDecoder, services.ConnectionSignatures, services.PacketSignatures, services.SecureRandom,
                null!));
    }
}
