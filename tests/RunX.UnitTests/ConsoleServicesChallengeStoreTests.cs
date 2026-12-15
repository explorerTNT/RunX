using System.Buffers.Binary;
using RunX.ConsoleServices.Adapters;
using RunX.ConsoleServices.Domain;
using RunX.UnitTests.Support.ConsoleServices;

namespace RunX.UnitTests;

/// <summary>
/// Вызовы dauth в памяти: сохранённый вызов находится, истёкший не находится и удаляется,
/// при превышении предела вытесняются самые старые вызовы.
/// </summary>
public sealed class ConsoleServicesChallengeStoreTests
{
    [Fact]
    public async Task Save_ThenFind_ReturnsTheChallenge()
    {
        var clock = new ManualTimeProvider();
        var store = new InMemoryDauthChallengeStore(clock);
        var challenge = CreateChallenge(clock, 1);

        await store.SaveAsync(challenge, CancellationToken.None);
        var found = await store.FindAsync(challenge.Encoded, CancellationToken.None);

        Assert.Equal(challenge, found);
        Assert.Equal(1, store.Count);
    }

    [Fact]
    public async Task Find_ReturnsNullForUnknownChallenge()
    {
        var clock = new ManualTimeProvider();
        var store = new InMemoryDauthChallengeStore(clock);
        await store.SaveAsync(CreateChallenge(clock, 1), CancellationToken.None);

        Assert.Null(await store.FindAsync(CreateChallenge(clock, 2).Encoded, CancellationToken.None));
    }

    [Fact]
    public async Task Find_ReturnsNullAfterExpiry()
    {
        var clock = new ManualTimeProvider();
        var store = new InMemoryDauthChallengeStore(clock);
        var challenge = CreateChallenge(clock, 1);
        await store.SaveAsync(challenge, CancellationToken.None);

        clock.Advance(DauthChallenge.Lifetime);
        var found = await store.FindAsync(challenge.Encoded, CancellationToken.None);

        Assert.Null(found);
    }

    [Fact]
    public async Task Save_RemovesExpiredChallenges()
    {
        var clock = new ManualTimeProvider();
        var store = new InMemoryDauthChallengeStore(clock);
        await store.SaveAsync(CreateChallenge(clock, 1), CancellationToken.None);
        await store.SaveAsync(CreateChallenge(clock, 2), CancellationToken.None);
        clock.Advance(DauthChallenge.Lifetime);

        await store.SaveAsync(CreateChallenge(clock, 3), CancellationToken.None);

        Assert.Equal(1, store.Count);
        Assert.NotNull(await store.FindAsync(CreateChallenge(clock, 3).Encoded, CancellationToken.None));
    }

    [Fact]
    public async Task Save_BeyondLimit_EvictsOldestChallenges()
    {
        var clock = new ManualTimeProvider();
        var store = new InMemoryDauthChallengeStore(clock);

        // Вызовы идут подряд, пока предел не будет превышен на один.
        for (var seed = 1; seed <= InMemoryDauthChallengeStore.MaxChallenges + 1; seed++)
        {
            await store.SaveAsync(CreateChallenge(clock, seed), CancellationToken.None);
        }

        Assert.Equal(InMemoryDauthChallengeStore.MaxChallenges, store.Count);
        Assert.Null(await store.FindAsync(CreateChallenge(clock, 1).Encoded, CancellationToken.None));
        var newest = CreateChallenge(clock, InMemoryDauthChallengeStore.MaxChallenges + 1);
        Assert.NotNull(await store.FindAsync(newest.Encoded, CancellationToken.None));
    }

    [Fact]
    public async Task Save_SameChallengeTwice_CountsOnce()
    {
        var clock = new ManualTimeProvider();
        var store = new InMemoryDauthChallengeStore(clock);
        var challenge = CreateChallenge(clock, 1);

        await store.SaveAsync(challenge, CancellationToken.None);
        await store.SaveAsync(challenge, CancellationToken.None);

        Assert.Equal(1, store.Count);
    }

    [Fact]
    public async Task Save_Cancelled_Throws()
    {
        var store = new InMemoryDauthChallengeStore(new ManualTimeProvider());
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => store.SaveAsync(CreateChallenge(new ManualTimeProvider(), 1), cancellation.Token));
    }

    // Вызов из детерминированных байт: номер запроса задаёт содержимое, старшие 4 байта вызова равны номеру.
    private static DauthChallenge CreateChallenge(ManualTimeProvider clock, int seed)
    {
        var nonce = new byte[DauthChallenge.ChallengeSize];
        var data = new byte[DauthChallenge.DataSize];
        BinaryPrimitives.WriteInt32BigEndian(nonce, seed);
        for (var index = 4; index < nonce.Length; index++)
        {
            nonce[index] = (byte)(seed + index * 7);
        }

        for (var index = 0; index < data.Length; index++)
        {
            data[index] = (byte)(seed * 13 + index * 5);
        }

        return new DauthChallenge(nonce, data, clock.UtcNow + DauthChallenge.Lifetime);
    }

    [Fact]
    public void Arguments_AreValidated()
    {
        Assert.Throws<ArgumentNullException>(() => new InMemoryDauthChallengeStore(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SystemConsoleRandom().NextBytes(0));
    }

    [Fact]
    public void SystemConsoleRandom_ReturnsRequestedLengthAndDifferentValues()
    {
        var random = new SystemConsoleRandom();

        var first = random.NextBytes(DauthChallenge.ChallengeSize);
        var second = random.NextBytes(DauthChallenge.ChallengeSize);

        Assert.Equal(DauthChallenge.ChallengeSize, first.Length);
        Assert.NotEqual(first, second);
    }
}
