using RunX.Admin;
using RunX.Admin.Adapters.Security;

namespace RunX.AdminTests;

/// <summary>
/// Проверки отпечатка учётной записи администратора: он меняется при смене хеша пароля
/// и различается для разных администраторов.
/// </summary>
public sealed class AdminStampTests
{
    private const string Hash = "pbkdf2-sha256$210000$c2FsdA$aGFzaA";

    [Fact]
    public void Compute_IsStableForSameInput()
    {
        Assert.Equal(AdminStamp.Compute("owner", Hash), AdminStamp.Compute("owner", Hash));
    }

    [Fact]
    public void Compute_ChangesWithPasswordHashAndName()
    {
        var original = AdminStamp.Compute("owner", Hash);

        Assert.NotEqual(original, AdminStamp.Compute("owner", Hash + "x"));
        Assert.NotEqual(original, AdminStamp.Compute("other", Hash));
    }

    [Fact]
    public void Compute_DoesNotContainItsInput()
    {
        var stamp = AdminStamp.Compute("owner", Hash);

        Assert.DoesNotContain(Hash, stamp, StringComparison.Ordinal);
        Assert.DoesNotContain("owner", stamp, StringComparison.Ordinal);
    }

    [Fact]
    public void Principal_CarriesNameRoleAndStamp()
    {
        var principal = AdminPrincipalFactory.Create("owner", Hash);

        Assert.Equal("owner", principal.Identity!.Name);
        Assert.True(principal.IsInRole(AdminAuthentication.RoleValue));
        Assert.Equal(AdminStamp.Compute("owner", Hash), principal.FindFirst(AdminAuthentication.StampClaimType)!.Value);
    }
}
