using System.Buffers.Text;
using RunX.ConsoleServices.Domain;
using RunX.UnitTests.Support.ConsoleServices;

namespace RunX.UnitTests;

/// <summary>
/// Вызов dauth: 35 байт вызова и 16 байт данных, каждый раз новые, срок одна минута.
/// Выданный вызов принимается, истёкший, неизвестный и некорректный не принимаются.
/// </summary>
public sealed class ConsoleServicesChallengeTests
{
    [Fact]
    public async Task Create_Has35ChallengeBytesAnd16DataBytes()
    {
        var context = new ConsoleServicesChallengeContext();
        var challenge = await context.Service.CreateAsync(CancellationToken.None);

        Assert.Equal(35, challenge.Nonce.Length);
        Assert.Equal(16, challenge.Data.Length);
        Assert.Equal(challenge.Nonce.ToArray(), Base64Url.DecodeFromChars(challenge.Encoded));
        Assert.Equal(challenge.Data.ToArray(), Base64Url.DecodeFromChars(challenge.EncodedData));

        // base64url без дополнения: 35 байт дают 47 знаков, 16 байт дают 22 знака.
        Assert.Equal(47, challenge.Encoded.Length);
        Assert.Equal(22, challenge.EncodedData.Length);
        Assert.DoesNotContain("=", challenge.Encoded);
        Assert.DoesNotContain("=", challenge.EncodedData);
        Assert.Equal(context.Clock.UtcNow.AddMinutes(1), challenge.ExpiresAt);
        Assert.Equal(challenge, Assert.Single(context.Store.Challenges));
    }

    [Fact]
    public async Task Create_ChallengesAreDifferentEveryTime()
    {
        var context = new ConsoleServicesChallengeContext();

        var first = await context.Service.CreateAsync(CancellationToken.None);
        var second = await context.Service.CreateAsync(CancellationToken.None);

        Assert.NotEqual(first.Encoded, second.Encoded);
        Assert.NotEqual(first.EncodedData, second.EncodedData);
        Assert.Equal(2, context.Store.Challenges.Count);
    }

    [Fact]
    public async Task Create_RequestsChallengeAndDataSizesFromGenerator()
    {
        var context = new ConsoleServicesChallengeContext();

        await context.Service.CreateAsync(CancellationToken.None);

        Assert.Equal([35, 16], context.Random.RequestedSizes);
    }

    [Fact]
    public async Task Create_Cancelled_Throws()
    {
        var context = new ConsoleServicesChallengeContext();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => context.Service.CreateAsync(cancellation.Token));
        Assert.Empty(context.Store.Challenges);
    }

    [Fact]
    public async Task Check_IssuedChallengeIsValid()
    {
        var context = new ConsoleServicesChallengeContext();
        var challenge = await context.Service.CreateAsync(CancellationToken.None);

        var check = await context.Service.CheckAsync(challenge.Encoded, CancellationToken.None);

        Assert.Equal(DauthChallengeCheck.Valid, check);
    }

    [Fact]
    public async Task Check_ExpiredChallengeIsRejected()
    {
        var context = new ConsoleServicesChallengeContext();
        var challenge = await context.Service.CreateAsync(CancellationToken.None);

        // За секунду до истечения вызов ещё действует, ровно через минуту уже нет.
        context.Clock.Advance(DauthChallenge.Lifetime - TimeSpan.FromSeconds(1));
        Assert.Equal(DauthChallengeCheck.Valid, await context.Service.CheckAsync(challenge.Encoded, CancellationToken.None));
        context.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(DauthChallengeCheck.Expired, await context.Service.CheckAsync(challenge.Encoded, CancellationToken.None));
    }

    [Fact]
    public async Task Check_UnknownChallengeIsRejected()
    {
        var context = new ConsoleServicesChallengeContext();
        await context.Service.CreateAsync(CancellationToken.None);

        // Корректная запись base64url, но такой вызов не выдавался.
        var check = await context.Service.CheckAsync(Base64Url.EncodeToString(new byte[35]), CancellationToken.None);

        Assert.Equal(DauthChallengeCheck.Unknown, check);
    }

    [Fact]
    public async Task Check_PaddedChallengeIsAccepted()
    {
        var context = new ConsoleServicesChallengeContext();
        var challenge = await context.Service.CreateAsync(CancellationToken.None);

        var check = await context.Service.CheckAsync(challenge.Encoded + "=", CancellationToken.None);

        Assert.Equal(DauthChallengeCheck.Valid, check);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("!!!")]
    [InlineData("not+base64/url")]
    public async Task Check_MalformedChallengeIsRejected(string? encoded)
    {
        var context = new ConsoleServicesChallengeContext();

        var check = await context.Service.CheckAsync(encoded, CancellationToken.None);

        Assert.Equal(DauthChallengeCheck.Malformed, check);
    }

    [Fact]
    public async Task Check_Cancelled_Throws()
    {
        var context = new ConsoleServicesChallengeContext();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => context.Service.CheckAsync("AAAA", cancellation.Token));
    }

    [Fact]
    public void Constructor_RejectsMissingDependencies()
    {
        var clock = new ManualTimeProvider();
        var random = new SequentialConsoleRandom();
        var store = new RecordingChallengeStore();

        Assert.Throws<ArgumentNullException>(() => new DauthChallengeService(null!, random, clock));
        Assert.Throws<ArgumentNullException>(() => new DauthChallengeService(store, null!, clock));
        Assert.Throws<ArgumentNullException>(() => new DauthChallengeService(store, random, null!));
    }

    [Fact]
    public void Challenge_RejectsWrongSizes()
    {
        Assert.Throws<ArgumentException>(() => new DauthChallenge(new byte[34], new byte[16], ManualTimeProvider.Start));
        Assert.Throws<ArgumentException>(() => new DauthChallenge(new byte[35], new byte[15], ManualTimeProvider.Start));
    }

    [Fact]
    public void Challenge_TextFormDoesNotExposeBytes()
    {
        var challenge = new DauthChallenge(new byte[35], new byte[16], ManualTimeProvider.Start);

        Assert.DoesNotContain(challenge.Encoded, challenge.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(challenge.EncodedData, challenge.ToString(), StringComparison.Ordinal);
    }
}
