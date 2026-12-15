using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RunX.Admin.Domain;
using RunX.Admin.Ports;

namespace RunX.Admin.Pages.Admin;

/// <summary>
/// Страница входа. Пароль проверяется по хешу из конфигурации; при неизвестном имени
/// выполняется такая же проверка по фиктивному хешу, чтобы время ответа не выдавало
/// существование администратора. Пароль и хеш в журнал не пишутся, неудачные попытки
/// логируются только с минимизированным адресом.
/// </summary>
[AllowAnonymous]
public sealed class LoginModel(
    IOptions<AdminOptions> options,
    IPasswordHasher hasher,
    IAuditLog audit,
    IAdminClock clock,
    ILogger<LoginModel> logger) : PageModel
{
    private const string GenericError = "Неверное имя или пароль.";

    /// <summary>Локальный адрес, куда перейти после входа.</summary>
    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    /// <summary>Сообщение об ошибке или null.</summary>
    public string? Error { get; private set; }

    /// <summary>Введённое имя, возвращается в форму после ошибки.</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>Показывает форму; уже вошедшего перенаправляет в панель.</summary>
    public IActionResult OnGet() =>
        User.Identity?.IsAuthenticated == true ? LocalRedirect(LocalTarget()) : Page();

    /// <summary>Проверяет имя и пароль, выполняет вход и записывает успех в аудит.</summary>
    public async Task<IActionResult> OnPostAsync(
        [FromForm(Name = "name")] string? name,
        [FromForm(Name = "password")] string? password,
        [FromForm(Name = "returnUrl")] string? returnUrl,
        CancellationToken cancellationToken)
    {
        ReturnUrl = returnUrl;
        Name = name?.Trim() ?? string.Empty;
        var ipPrefix = IpMinimizer.Minimize(HttpContext.Connection.RemoteIpAddress);

        if (Name.Length == 0
            || Name.Length > AdminAuthentication.MaxNameLength
            || password is null
            || password.Length == 0
            || password.Length > AdminPasswordTool.MaxPasswordLength)
        {
            Error = GenericError;
            return Page();
        }

        var administrator = options.Value.Administrators.FirstOrDefault(candidate =>
            string.Equals(candidate.Name, Name, StringComparison.OrdinalIgnoreCase));
        var verified = administrator is null
            ? hasher.VerifyUnknown(password)
            : hasher.Verify(administrator.PasswordHash, password);
        if (administrator is null || !verified)
        {
            logger.LogWarning("Неудачная попытка входа в панель администратора с адреса {IpPrefix}.", ipPrefix);
            Error = GenericError;
            return Page();
        }

        var now = clock.UtcNow;
        var properties = new AuthenticationProperties
        {
            IsPersistent = true,
            ExpiresUtc = now + options.Value.SessionLifetime,
            AllowRefresh = false,
        };
        await HttpContext.SignInAsync(
            AdminAuthentication.Scheme,
            AdminPrincipalFactory.Create(administrator.Name, administrator.PasswordHash),
            properties);
        await audit.RecordAsync(
            AuditEntry.Pending(
                now,
                new AdminActor(administrator.Name, ipPrefix),
                AdminActions.Login,
                AuditTarget.Admin,
                administrator.Name,
                "Вход по паролю."),
            cancellationToken);
        return LocalRedirect(LocalTarget());
    }

    // После входа ведём только на локальный адрес: внешний ReturnUrl не допускается.
    private string LocalTarget() => Url.IsLocalUrl(ReturnUrl) ? ReturnUrl : AdminAuthentication.RootPath;
}
