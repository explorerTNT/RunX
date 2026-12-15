using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.SecurityTests;

/// <summary>
/// Выданная сессия не раскрывает токен доступа в текстовом виде: такое значение попадает в журналы и отчёты об ошибках.
/// </summary>
public class IdentityIssuedSessionSecurityTests
{
    [Fact]
    public void ToString_DoesNotExposeAccessToken()
    {
        const string token = "u.this-secret-must-not-appear-in-logs";
        var issued = new IssuedSession(7, new AccountId(42), SessionKind.User, DateTimeOffset.UnixEpoch.AddHours(1), token);

        var text = issued.ToString();

        Assert.DoesNotContain(token, text, StringComparison.Ordinal);
        Assert.DoesNotContain("this-secret", text, StringComparison.Ordinal);
        Assert.Contains("7", text, StringComparison.Ordinal);
    }
}
