using RunX.Identity.Domain;

namespace RunX.UnitTests;

/// <summary>
/// Политика пароля: от 10 до 128 байт UTF-8, не совпадает с ником без учёта регистра,
/// не из одного повторённого символа, без правил состава.
/// </summary>
public class IdentityPasswordPolicyTests
{
    private static readonly Nickname Nickname = Nickname.Create("Player");

    [Theory]
    [InlineData("0123456789")]
    [InlineData("abcdefghij")]
    [InlineData("ABCDEFGHIJ")]
    [InlineData("a1!b2@c3#d")]
    public void Validate_AcceptsPasswordsOfTenBytesOrMore(string password)
    {
        Assert.Null(PasswordPolicy.Validate(password, Nickname));
        Assert.True(PasswordPolicy.IsAcceptable(password, Nickname));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("012345678")]
    public void Validate_RejectsPasswordsShorterThanTenBytes(string? password)
    {
        Assert.Equal(IdentityError.WeakPassword, PasswordPolicy.Validate(password, Nickname));
    }

    [Fact]
    public void Validate_AcceptsExactly128Bytes()
    {
        var password = new string('a', 127) + "b";

        Assert.Equal(128, System.Text.Encoding.UTF8.GetByteCount(password));
        Assert.Null(PasswordPolicy.Validate(password, Nickname));
    }

    [Fact]
    public void Validate_Rejects129Bytes()
    {
        var password = new string('a', 128) + "b";

        Assert.Equal(IdentityError.WeakPassword, PasswordPolicy.Validate(password, Nickname));
    }

    [Theory]
    [InlineData("aaaaaaaaaaaa")]
    [InlineData("______________")]
    [InlineData("0000000000")]
    public void Validate_RejectsSingleRepeatedCharacter(string password)
    {
        Assert.Equal(IdentityError.WeakPassword, PasswordPolicy.Validate(password, Nickname));
    }

    [Fact]
    public void Validate_AcceptsAlmostRepeatedCharacters()
    {
        Assert.Null(PasswordPolicy.Validate("aaaaaaaaaaab", Nickname));
    }

    [Theory]
    [InlineData("PlayerOne2026")]
    [InlineData("playerone2026")]
    [InlineData("PLAYERONE2026")]
    public void Validate_RejectsPasswordEqualToNicknameIgnoringCase(string password)
    {
        var nickname = Nickname.Create("PlayerOne2026");

        Assert.Equal(IdentityError.WeakPassword, PasswordPolicy.Validate(password, nickname));
    }

    [Fact]
    public void Validate_AcceptsPasswordDifferentFromNickname()
    {
        var nickname = Nickname.Create("PlayerOne2026");

        Assert.Null(PasswordPolicy.Validate("PlayerOne2026!", nickname));
    }

    [Fact]
    public void Validate_CountsUtf8BytesNotCharacters()
    {
        // Кириллическая буква занимает два байта: 5 букв дают 10 байт, 4 буквы дают 8 байт.
        Assert.Null(PasswordPolicy.Validate("абвгд", Nickname));
        Assert.Equal(IdentityError.WeakPassword, PasswordPolicy.Validate("абвг", Nickname));
        Assert.Equal(IdentityError.WeakPassword, PasswordPolicy.Validate("аааааа", Nickname));
    }

    [Fact]
    public void Validate_HasNoCompositionRules()
    {
        Assert.Null(PasswordPolicy.Validate("123456789012", Nickname));
        Assert.Null(PasswordPolicy.Validate("abcdefghijkl", Nickname));
        Assert.Null(PasswordPolicy.Validate("ABCDEFGHIJKL", Nickname));
    }
}
