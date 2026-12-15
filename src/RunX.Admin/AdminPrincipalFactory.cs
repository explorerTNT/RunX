using System.Security.Claims;
using RunX.Admin.Adapters.Security;

namespace RunX.Admin;

/// <summary>
/// Принципал администратора для cookie: имя, роль и отпечаток учётной записи. Отпечаток
/// проверяется при каждом запросе, поэтому после смены пароля старый cookie перестаёт
/// действовать.
/// </summary>
public static class AdminPrincipalFactory
{
    /// <summary>Создаёт принципал администратора с именем <paramref name="name"/> и его хешем пароля.</summary>
    public static ClaimsPrincipal Create(string name, string passwordHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);

        var identity = new ClaimsIdentity(AdminAuthentication.Scheme);
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, name));
        identity.AddClaim(new Claim(ClaimTypes.Name, name));
        identity.AddClaim(new Claim(ClaimTypes.Role, AdminAuthentication.RoleValue));
        identity.AddClaim(new Claim(AdminAuthentication.StampClaimType, AdminStamp.Compute(name, passwordHash)));
        return new ClaimsPrincipal(identity);
    }
}
