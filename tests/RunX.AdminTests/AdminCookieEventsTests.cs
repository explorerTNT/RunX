using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using RunX.Admin;
using RunX.Admin.Adapters.Security;

namespace RunX.AdminTests;

/// <summary>
/// Проверки событий cookie: сессия отвергается, когда администратора нет в конфигурации
/// или его хеш пароля изменился; JSON-запросы получают 401 вместо перенаправления.
/// </summary>
public sealed class AdminCookieEventsTests
{
    private const string Hash = "pbkdf2-sha256$210000$c2FsdA$aGFzaA";
    private const string OtherHash = "pbkdf2-sha256$210000$c2FsdB$aGFzaGI";

    [Fact]
    public async Task ValidatePrincipal_AcceptsKnownAdministratorWithCurrentStamp()
    {
        var events = new AdminCookieEvents(Options.Create(OptionsWith(Hash)));
        var context = ContextFor(AdminPrincipalFactory.Create("owner", Hash));

        await events.ValidatePrincipal(context);

        Assert.NotNull(context.Principal);
    }

    [Fact]
    public async Task ValidatePrincipal_RejectsUnknownAdministrator()
    {
        var events = new AdminCookieEvents(Options.Create(OptionsWith(Hash)));
        var context = ContextFor(AdminPrincipalFactory.Create("gone", Hash));

        await events.ValidatePrincipal(context);

        Assert.Null(context.Principal);
    }

    [Fact]
    public async Task ValidatePrincipal_RejectsCookieAfterPasswordChange()
    {
        var events = new AdminCookieEvents(Options.Create(OptionsWith(OtherHash)));
        var context = ContextFor(AdminPrincipalFactory.Create("owner", Hash));

        await events.ValidatePrincipal(context);

        Assert.Null(context.Principal);
    }

    [Fact]
    public async Task RedirectToLogin_Returns401ForJsonRoutes()
    {
        var events = new AdminCookieEvents(Options.Create(OptionsWith(Hash)));
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Path = "/admin/api/status";
        var context = Context(httpContext, "http://localhost/admin/login");

        await events.RedirectToLogin(context);

        Assert.Equal(StatusCodes.Status401Unauthorized, httpContext.Response.StatusCode);
        Assert.False(httpContext.Response.Headers.ContainsKey("Location"));
    }

    [Fact]
    public async Task RedirectToLogin_RedirectsPages()
    {
        var events = new AdminCookieEvents(Options.Create(OptionsWith(Hash)));
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Path = "/admin/accounts";
        var context = Context(httpContext, "http://localhost/admin/login?ReturnUrl=%2Fadmin%2Faccounts");

        await events.RedirectToLogin(context);

        Assert.StartsWith("http://localhost/admin/login", httpContext.Response.Headers.Location.ToString(), StringComparison.Ordinal);
        Assert.NotEqual(StatusCodes.Status401Unauthorized, httpContext.Response.StatusCode);
    }

    [Fact]
    public async Task RedirectToAccessDenied_Returns403()
    {
        var events = new AdminCookieEvents(Options.Create(OptionsWith(Hash)));
        var httpContext = new DefaultHttpContext();
        var context = Context(httpContext, "http://localhost/admin/login");

        await events.RedirectToAccessDenied(context);

        Assert.Equal(StatusCodes.Status403Forbidden, httpContext.Response.StatusCode);
    }

    private static AdminOptions OptionsWith(string passwordHash) => new()
    {
        Administrators = [new AdministratorCredentials { Name = "owner", PasswordHash = passwordHash }],
    };

    private static RedirectContext<CookieAuthenticationOptions> Context(DefaultHttpContext httpContext, string redirectUri) =>
        new(httpContext, Scheme(), new CookieAuthenticationOptions(), new AuthenticationProperties(), redirectUri);

    private static CookieValidatePrincipalContext ContextFor(ClaimsPrincipal principal) =>
        new(new DefaultHttpContext(), Scheme(), new CookieAuthenticationOptions(), new AuthenticationTicket(principal, AdminAuthentication.Scheme));

    private static AuthenticationScheme Scheme() => new(AdminAuthentication.Scheme, null, typeof(CookieAuthenticationHandler));
}
