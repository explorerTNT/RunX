using RunX.Identity.Domain;

namespace RunX.UnitTests;

/// <summary>
/// Правила ника: допустимые символы и длина, нормализация и сравнение без учёта регистра.
/// </summary>
public class IdentityNicknameTests
{
    [Theory]
    [InlineData("abc")]
    [InlineData("Player_1")]
    [InlineData("123")]
    [InlineData("a_b")]
    [InlineData("abcdefghijklmnop")]
    public void TryCreate_AcceptsAllowedNicknames(string value)
    {
        var created = Nickname.TryCreate(value, out var nickname);

        Assert.True(created);
        Assert.False(nickname.IsEmpty);
        Assert.Equal(value, nickname.Display);
        Assert.Equal(value.ToLowerInvariant(), nickname.Normalized);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ab")]
    [InlineData("abcdefghijklmnopq")]
    [InlineData(" player")]
    [InlineData("player ")]
    [InlineData("play er")]
    [InlineData("player-1")]
    [InlineData("player.1")]
    [InlineData("игрок")]
    [InlineData("play\ner")]
    public void TryCreate_RejectsInvalidNicknames(string? value)
    {
        var created = Nickname.TryCreate(value, out var nickname);

        Assert.False(created);
        Assert.True(nickname.IsEmpty);
        Assert.Equal(string.Empty, nickname.Display);
    }

    [Fact]
    public void Create_NormalizesToLowerCase()
    {
        var nickname = Nickname.Create("Player_One");

        Assert.Equal("Player_One", nickname.Display);
        Assert.Equal("player_one", nickname.Normalized);
    }

    [Fact]
    public void Equality_IgnoresCase()
    {
        var left = Nickname.Create("Alice");
        var right = Nickname.Create("aLiCe");
        var other = Nickname.Create("Bob");

        Assert.Equal(left, right);
        Assert.True(left == right);
        Assert.False(left != right);
        Assert.Equal(left.GetHashCode(), right.GetHashCode());
        Assert.NotEqual(left, other);
        Assert.True(left != other);
        Assert.True(left.Equals((object)right));
    }

    [Fact]
    public void Create_Invalid_ThrowsFormatException()
    {
        Assert.Throws<FormatException>(() => Nickname.Create("a"));
        Assert.Throws<FormatException>(() => Nickname.Create("ель"));
    }

    [Fact]
    public void Default_IsEmptyAndEqualToDefault()
    {
        var nickname = default(Nickname);

        Assert.True(nickname.IsEmpty);
        Assert.Equal(default, nickname);
        Assert.NotEqual(default, Nickname.Create("abc"));
    }

    [Fact]
    public void ToString_ReturnsDisplayForm()
    {
        Assert.Equal("Player_One", Nickname.Create("Player_One").ToString());
    }
}
