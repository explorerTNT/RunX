using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using RunX.Admin.Adapters.Security;

namespace RunX.Admin;

/// <summary>
/// События cookie панели. При каждом запросе сверяет отпечаток из cookie с текущей
/// конфигурацией: удалённый из конфигурации администратор или изменённый пароль завершают
/// сессию. Для JSON-маршрутов анонимный запрос получает 401 вместо перенаправления.
/// </summary>
public sealed class AdminCookieEvents(IOptions<AdminOptions> options) : CookieAuthenticationEvents
{
    /// <inheritdoc />
    public override Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var principal = context.Principal;
        var name = principal?.Identity?.Name;
        var stamp = principal?.FindFirst(AdminAuthentication.StampClaimType)?.Value;
        var administrator = FindAdministrator(name);

        if (administrator is null || stamp is null || !StampEquals(stamp, administrator.PasswordHash, administrator.Name))
        {
            context.RejectPrincipal();
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public override Task RedirectToLogin(RedirectContext<CookieAuthenticationOptions> context)
    {
        if (IsApiRequest(context.Request))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        }

        return base.RedirectToLogin(context);
    }

    /// <inheritdoc />
    public override async Task RedirectToAccessDenied(RedirectContext<CookieAuthenticationOptions> context)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        context.Response.ContentType = "text/plain; charset=utf-8";
        await context.Response.WriteAsync("Доступ запрещён.", context.HttpContext.RequestAborted);
    }

    private AdministratorCredentials? FindAdministrator(string? name) =>
        name is null
            ? null
            : options.Value.Administrators.FirstOrDefault(candidate =>
                string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase));

    // Отпечаток сравнивается за постоянное время, как и пароль при входе.
    private static bool StampEquals(string expected, string passwordHash, string name) =>
        CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(AdminStamp.Compute(name, passwordHash)));

    private static bool IsApiRequest(HttpRequest request) =>
        request.Path.StartsWithSegments(AdminAuthentication.ApiPathPrefix.TrimEnd('/'));
}
