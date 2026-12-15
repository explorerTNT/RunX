using RunX.Devices;
using RunX.Devices.Adapters;
using RunX.Devices.Domain;
using RunX.Devices.Ports;
using RunX.Identity.Adapters;
using RunX.Identity.Domain;
using RunX.UnitTests.Support.Devices;
using RunX.UnitTests.Support.Identity;

namespace RunX.UnitTests;

/// <summary>
/// Фабрика конфигурации и адаптеры: ядро собирается с адаптерами по умолчанию,
/// адаптеры заменяются через порты, настройки проверяются.
/// </summary>
public class DevicesModuleTests
{
    private static DevicesStores EmptyStores { get; } =
        new(new MemoryDeviceRepository(), new MemoryDeviceChallengeStore(), new MemoryDeviceSessionStore(), new MemoryDeviceUnitOfWork());

    private static IDeviceSessionDirectory EmptyDirectory { get; } =
        new MemoryDeviceSessionDirectory(new MemorySessionRepository(), new MemoryAccountRepository(), new ManualIdentityClock());

    [Fact]
    public void CreateServices_ReturnsServicesBehindPorts()
    {
        var identity = IdentityTestContext.Create();
        var options = new DevicesOptions();
        var clock = new ManualIdentityClock();
        var audit = new RecordingDeviceAudit();
        var secrets = new SequentialSecretGenerator();
        var verifier = new EcdsaDeviceKeyVerifier();
        var directory = EmptyDirectory;

        var services = DevicesModule.CreateServices(
            EmptyStores, identity.Services.AccountDirectory, identity.Services.SessionIssuer, directory, options, clock, audit, secrets, verifier);

        Assert.Same(options, services.Options);
        Assert.Same(clock, services.Clock);
        Assert.Same(audit, services.Audit);
        Assert.Same(secrets, services.Secrets);
        Assert.Same(verifier, services.KeyVerifier);
        Assert.Same(directory, services.SessionDirectory);
        Assert.NotNull(services.Binding);
        Assert.NotNull(services.Challenge);
        Assert.NotNull(services.SignIn);
        Assert.NotNull(services.Revocation);
    }

    [Fact]
    public void CreateServices_UsesDefaultAdaptersWhenNotGiven()
    {
        var services = Create(IdentityTestContext.Create());

        Assert.IsType<SystemIdentityClock>(services.Clock);
        Assert.IsType<NullDeviceAudit>(services.Audit);
        Assert.IsType<RandomSecretGenerator>(services.Secrets);
        Assert.IsType<EcdsaDeviceKeyVerifier>(services.KeyVerifier);
    }

    [Fact]
    public void CreateServices_DefaultOptionsAreSpecified()
    {
        var services = Create(IdentityTestContext.Create());

        Assert.Equal(8, services.Options.MaxDevicesPerAccount);
        Assert.Equal(TimeSpan.FromMinutes(2), services.Options.ChallengeLifetime);
    }

    [Theory]
    [InlineData(0, 120)]
    [InlineData(9, 120)]
    [InlineData(8, 0)]
    [InlineData(8, 121)]
    public void CreateServices_InvalidOptions_Throws(int deviceLimit, int challengeSeconds)
    {
        var options = new DevicesOptions { MaxDevicesPerAccount = deviceLimit, ChallengeLifetime = TimeSpan.FromSeconds(challengeSeconds) };

        Assert.Throws<ArgumentException>(() => Create(IdentityTestContext.Create(), options));
    }

    [Fact]
    public void CreateServices_NullArguments_Throw()
    {
        var identity = IdentityTestContext.Create().Services;

        Assert.Throws<ArgumentNullException>(() => DevicesModule.CreateServices(null!, identity.AccountDirectory, identity.SessionIssuer, EmptyDirectory));
        Assert.Throws<ArgumentNullException>(() => DevicesModule.CreateServices(
            new DevicesStores(null!, new MemoryDeviceChallengeStore(), new MemoryDeviceSessionStore(), new MemoryDeviceUnitOfWork()),
            identity.AccountDirectory, identity.SessionIssuer, EmptyDirectory));
        Assert.Throws<ArgumentNullException>(() => DevicesModule.CreateServices(
            new DevicesStores(new MemoryDeviceRepository(), null!, new MemoryDeviceSessionStore(), new MemoryDeviceUnitOfWork()),
            identity.AccountDirectory, identity.SessionIssuer, EmptyDirectory));
        Assert.Throws<ArgumentNullException>(() => DevicesModule.CreateServices(
            new DevicesStores(new MemoryDeviceRepository(), new MemoryDeviceChallengeStore(), null!, new MemoryDeviceUnitOfWork()),
            identity.AccountDirectory, identity.SessionIssuer, EmptyDirectory));
        Assert.Throws<ArgumentNullException>(() => DevicesModule.CreateServices(
            new DevicesStores(new MemoryDeviceRepository(), new MemoryDeviceChallengeStore(), new MemoryDeviceSessionStore(), null!),
            identity.AccountDirectory, identity.SessionIssuer, EmptyDirectory));
        Assert.Throws<ArgumentNullException>(() => DevicesModule.CreateServices(EmptyStores, null!, identity.SessionIssuer, EmptyDirectory));
        Assert.Throws<ArgumentNullException>(() => DevicesModule.CreateServices(EmptyStores, identity.AccountDirectory, null!, EmptyDirectory));
        Assert.Throws<ArgumentNullException>(() => DevicesModule.CreateServices(EmptyStores, identity.AccountDirectory, identity.SessionIssuer, null!));
    }

    [Fact]
    public void Constructor_NullService_Throws()
    {
        var services = DevicesTestContext.Create().Services;

        Assert.Throws<ArgumentNullException>(() => new DevicesServices(
            services.Options, services.Clock, services.Secrets, services.Audit, services.KeyVerifier, null!,
            services.Binding, services.Challenge, services.SignIn, services.Revocation));
        Assert.Throws<ArgumentNullException>(() => new DevicesServices(
            null!, services.Clock, services.Secrets, services.Audit, services.KeyVerifier, services.SessionDirectory,
            services.Binding, services.Challenge, services.SignIn, services.Revocation));
        Assert.Throws<ArgumentNullException>(() => new DevicesServices(
            services.Options, services.Clock, services.Secrets, services.Audit, services.KeyVerifier, services.SessionDirectory,
            services.Binding, services.Challenge, services.SignIn, null!));
    }

    [Fact]
    public async Task NullDeviceAudit_SwallowsEvents()
    {
        IDeviceAudit audit = new NullDeviceAudit();

        await audit.WriteAsync(DeviceAuditEvent.DeviceBound(new DeviceId(1), new AccountId(1), ManualIdentityClock.Start), CancellationToken.None);
    }

    private static DevicesServices Create(IdentityTestContext identity, DevicesOptions? options = null) =>
        DevicesModule.CreateServices(EmptyStores, identity.Services.AccountDirectory, identity.Services.SessionIssuer, EmptyDirectory, options);
}
