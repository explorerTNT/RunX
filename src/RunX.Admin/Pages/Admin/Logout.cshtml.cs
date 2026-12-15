using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace RunX.Admin.Pages.Admin;

/// <summary>
/// Выход из панели: только POST с antiforgery, чтобы сторонняя страница не могла
/// завершить сессию администратора. GET безопасно перенаправляет в панель.
/// </summary>
[AllowAnonymous]
public sealed class LogoutModel : PageModel
{
    /// <summary>GET ничего не меняет: перенаправляет на обзор.</summary>
    public IActionResult OnGet() => RedirectToPage("Index");

    /// <summary>Завершает сессию и перенаправляет на страницу входа.</summary>
    public async Task<IActionResult> OnPostAsync()
    {
        await HttpContext.SignOutAsync(AdminAuthentication.Scheme);
        return RedirectToPage("Login");
    }
}
