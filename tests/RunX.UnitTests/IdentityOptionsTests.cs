using RunX.Identity.Domain;

namespace RunX.UnitTests;

/// <summary>
/// Настройки Identity: значения по умолчанию из проектного документа и проверка границ.
/// </summary>
public class IdentityOptionsTests
{
    [Fact]
    public void Defaults_MatchSpec()
    {
        var options = new IdentityOptions();

        Assert.Equal(TimeSpan.FromDays(30), options.SessionLifetime);
        Assert.Equal(TimeSpan.FromMinutes(5), options.ActivityUpdateInterval);
        Assert.Equal(600_000, options.PasswordIterations);
        Assert.Equal(16, options.PasswordSaltLength);
        Assert.Equal(32, options.PasswordKeyLength);
        options.EnsureValid();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(9_999)]
    [InlineData(10_000_001)]
    public void EnsureValid_RejectsWrongIterations(int iterations)
    {
        var options = new IdentityOptions { PasswordIterations = iterations };

        Assert.Throws<ArgumentException>(() => options.EnsureValid());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(15)]
    [InlineData(1025)]
    public void EnsureValid_RejectsWrongSaltLength(int saltLength)
    {
        var options = new IdentityOptions { PasswordSaltLength = saltLength };

        Assert.Throws<ArgumentException>(() => options.EnsureValid());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(15)]
    [InlineData(1025)]
    public void EnsureValid_RejectsWrongKeyLength(int keyLength)
    {
        var options = new IdentityOptions { PasswordKeyLength = keyLength };

        Assert.Throws<ArgumentException>(() => options.EnsureValid());
    }

    [Fact]
    public void EnsureValid_RejectsNonPositiveSessionLifetime()
    {
        Assert.Throws<ArgumentException>(() => new IdentityOptions { SessionLifetime = TimeSpan.Zero }.EnsureValid());
        Assert.Throws<ArgumentException>(() => new IdentityOptions { SessionLifetime = TimeSpan.FromDays(-1) }.EnsureValid());
    }

    [Fact]
    public void EnsureValid_RejectsNegativeActivityInterval()
    {
        Assert.Throws<ArgumentException>(() => new IdentityOptions { ActivityUpdateInterval = TimeSpan.FromSeconds(-1) }.EnsureValid());
        new IdentityOptions { ActivityUpdateInterval = TimeSpan.Zero }.EnsureValid();
    }
}
