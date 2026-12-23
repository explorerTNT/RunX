using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RunX.Npln.Adapters;
using RunX.Npln.Domain;

namespace RunX.NplnTests.Schedule;

/// <summary>Фоновая служба ротации: строит набор при запуске и продлевает его до того, как он устареет.</summary>
public sealed class RotationKeeperTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 23, 10, 30, 0, TimeSpan.Zero);

    [Fact]
    public void Current_WithoutRotation_BuildsValidOneOnFirstRequest()
    {
        var keeper = Keeper(out var clock);

        var rotation = keeper.Current;

        Assert.NotNull(rotation);
        Assert.Empty(RotationRules.Problems(rotation, clock.GetUtcNow()));
        Assert.Equal("runx-" + Start.ToUnixTimeSeconds(), rotation.SetId);
    }

    [Fact]
    public async Task EnsureFresh_BeforeRenewDeadline_KeepsRotation_AndAfterIt_BuildsNewOne()
    {
        var keeper = Keeper(out var clock);
        await keeper.StartAsync(CancellationToken.None);
        var first = keeper.Current!;
        Assert.NotNull(clock.Tick);

        // До конца ротации больше недели: набор тот же, его идентификатор не меняется.
        clock.Advance(TimeSpan.FromDays(10));
        clock.Tick!();
        Assert.Same(first, keeper.Current);

        // До конца меньше недели: строится новый набор, уже опубликованные окна в нём те же.
        clock.Advance(TimeSpan.FromDays(14));
        var renewed = keeper.Current;

        Assert.NotSame(first, renewed);
        Assert.NotEqual(first.SetId, renewed!.SetId);
        Assert.True(renewed.ValidUntil > first.ValidUntil);
        var shared = first.Vs.Where(slot => slot.Window.Start >= renewed.Vs[0].Window.Start && slot.Window.Start < first.ValidUntil);
        Assert.Equal(shared.Count(), renewed.Vs.Count(slot => slot.Window.Start < first.ValidUntil));
        Assert.Equal(shared.Select(slot => slot.Window.Start), renewed.Vs.Where(slot => slot.Window.Start < first.ValidUntil).Select(slot => slot.Window.Start));
        Assert.Equal(shared.Select(slot => slot[VsRotationSlot.League].Rule), renewed.Vs.Where(slot => slot.Window.Start < first.ValidUntil).Select(slot => slot[VsRotationSlot.League].Rule));
        Assert.Equal(shared.Select(slot => slot.RegularStages[0]), renewed.Vs.Where(slot => slot.Window.Start < first.ValidUntil).Select(slot => slot.RegularStages[0]));

        await keeper.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task StartAndStop_CanBeRepeated()
    {
        var keeper = Keeper(out _);
        await keeper.StartAsync(CancellationToken.None);
        await keeper.StartAsync(CancellationToken.None);
        await keeper.StopAsync(CancellationToken.None);
        await keeper.StopAsync(CancellationToken.None);
    }

    private static RotationKeeper Keeper(out ScheduleTestClock clock)
    {
        clock = new ScheduleTestClock(Start);
        return new RotationKeeper(
            new InMemoryRotationStore(),
            new RotationGenerator(),
            Options.Create(new ScheduleOptions()),
            clock,
            NullLogger<RotationKeeper>.Instance);
    }
}
