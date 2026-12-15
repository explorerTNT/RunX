using RunX.Admin;
using RunX.Admin.Adapters.Security;

namespace RunX.AdminTests;

/// <summary>
/// Проверки команды генерации хеша: выводит пригодный хеш, не печатает пароль,
/// отвергает короткие и несовпадающие пароли и неверные аргументы.
/// </summary>
public sealed class AdminPasswordToolTests
{
    private const string Password = "very-secret-passphrase";

    [Fact]
    public void Run_PrintsUsableHashAndConfigurationHint()
    {
        using var output = new StringWriter();
        using var input = new StringReader(Password + "\n" + Password + "\n");

        var exitCode = AdminPasswordTool.Run([], input, output, new Pbkdf2PasswordHasher());

        var text = output.ToString();
        Assert.Equal(0, exitCode);
        var line = text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Single(candidate => candidate.StartsWith("pbkdf2-sha256$", StringComparison.Ordinal));
        Assert.True(new Pbkdf2PasswordHasher().Verify(line.Trim(), Password));
        Assert.Contains("Admin__Administrators__0__PasswordHash=", text, StringComparison.Ordinal);
        Assert.DoesNotContain(Password, text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("short", "short")]
    [InlineData(Password, "different-passphrase")]
    [InlineData("", "")]
    public void Run_RejectsWeakOrMismatchedPasswords(string first, string second)
    {
        using var output = new StringWriter();
        using var input = new StringReader(first + "\n" + second + "\n");

        var exitCode = AdminPasswordTool.Run([], input, output, new Pbkdf2PasswordHasher());

        Assert.Equal(2, exitCode);
        Assert.DoesNotContain("pbkdf2-sha256$", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Run_AcceptsCustomIterationsAboveMinimum()
    {
        using var output = new StringWriter();
        using var input = new StringReader(Password + "\n" + Password + "\n");

        var exitCode = AdminPasswordTool.Run(["--iterations", "220000"], input, output, new Pbkdf2PasswordHasher());

        Assert.Equal(0, exitCode);
        Assert.Contains("$220000$", output.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("--iterations", "1000")]
    [InlineData("--iterations", "abc")]
    [InlineData("unexpected")]
    public void Run_RejectsBadArguments(params string[] args)
    {
        using var output = new StringWriter();
        using var input = new StringReader(Password + "\n" + Password + "\n");

        Assert.Equal(2, AdminPasswordTool.Run(args, input, output, new Pbkdf2PasswordHasher()));
        Assert.Contains("Ошибка", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void IsHashCommand_RecognisesBothSpellings()
    {
        Assert.True(AdminPasswordTool.IsHashCommand("hash-password"));
        Assert.True(AdminPasswordTool.IsHashCommand("--hash-password"));
        Assert.False(AdminPasswordTool.IsHashCommand("run"));
    }
}
