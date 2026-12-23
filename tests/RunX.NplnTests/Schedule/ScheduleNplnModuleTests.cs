using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RunX.ConsoleServices.Adapters;
using RunX.ConsoleServices.Ports;
using RunX.Npln.Adapters;
using RunX.Npln.Ports;

namespace RunX.NplnTests.Schedule;

/// <summary>Регистрация группы расписаний: настройки из раздела Npln:Schedule и разрешение всех служб.</summary>
public sealed class ScheduleNplnModuleTests
{
    [Fact]
    public void AddScheduleNpln_BindsOptionsFromNplnScheduleSection()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Npln:Schedule:Horizon"] = "5.00:00:00",
            ["Npln:Schedule:RenewAhead"] = "1.00:00:00",
            ["Npln:Schedule:CheckInterval"] = "00:30:00",
        }).Build();

        using var provider = Services(configuration).BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<ScheduleOptions>>().Value;
        Assert.Equal(TimeSpan.FromDays(5), options.Horizon);
        Assert.Equal(TimeSpan.FromDays(1), options.RenewAhead);
        Assert.Equal(TimeSpan.FromMinutes(30), options.CheckInterval);
    }

    [Fact]
    public void AddScheduleNpln_WithoutConfiguration_KeepsDefaults_AndConfigureOverridesThem()
    {
        using var defaults = Services(null).BuildServiceProvider();
        using var configured = Services(null, options => options.Horizon = TimeSpan.FromDays(20)).BuildServiceProvider();

        Assert.Equal(TimeSpan.FromDays(30), defaults.GetRequiredService<IOptions<ScheduleOptions>>().Value.Horizon);
        Assert.Equal(TimeSpan.FromDays(20), configured.GetRequiredService<IOptions<ScheduleOptions>>().Value.Horizon);
    }

    [Fact]
    public async Task AddScheduleNpln_ForInconsistentSettings_KeepsHostFromStarting()
    {
        using var provider = Services(null, options => options.RenewAhead = TimeSpan.FromDays(40)).BuildServiceProvider();

        await Assert.ThrowsAsync<OptionsValidationException>(() => provider.GetRequiredService<RotationKeeper>().StartAsync(CancellationToken.None));
    }

    [Fact]
    public void AddScheduleNpln_ResolvesEveryServiceAndSharesTheClock()
    {
        var clock = new ScheduleTestClock(DateTimeOffset.UtcNow);
        var services = Services(null);
        services.AddSingleton<TimeProvider>(clock);
        using var provider = services.BuildServiceProvider();

        Assert.NotNull(provider.GetRequiredService<ScheduleService>());
        Assert.NotNull(provider.GetRequiredService<SplatfestService>());
        Assert.NotNull(provider.GetRequiredService<CounterSeasonService>());
        Assert.NotNull(provider.GetRequiredService<LeaderboardQueryService>());
        Assert.Same(provider.GetRequiredService<RotationKeeper>(), provider.GetServices<IHostedService>().Single(service => service is RotationKeeper));
        Assert.Same(clock, provider.GetRequiredService<TimeProvider>());
    }

    private static ServiceCollection Services(IConfiguration? configuration, Action<ScheduleOptions>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IConsoleDigest, SystemConsoleDigest>();
        services.AddSingleton<INplnUserRegistry, InMemoryUserRegistry>();
        services.AddScheduleNpln(configuration, configure);
        return services;
    }
}
