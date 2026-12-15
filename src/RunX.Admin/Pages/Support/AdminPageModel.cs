using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RunX.Admin.Domain;

namespace RunX.Admin.Pages;

/// <summary>
/// Общая основа страниц панели: исполнитель действия из принципала и адреса запроса,
/// а также единый разбор результата команды (не найдено, отказ, успех) с сообщением
/// через TempData и перенаправлением, чтобы обновление страницы не повторяло действие.
/// </summary>
public abstract class AdminPageModel : PageModel
{
    /// <summary>Ключ сообщения об успехе в TempData.</summary>
    public const string StatusKey = "Status";

    /// <summary>Ключ сообщения об ошибке в TempData.</summary>
    public const string ErrorKey = "Error";

    /// <summary>Администратор, от имени которого выполняется действие, с минимизированным адресом.</summary>
    protected AdminActor Actor => AdminActor.FromPrincipal(User, HttpContext.Connection.RemoteIpAddress);

    /// <summary>Перенаправляет со списком ошибок валидации формы.</summary>
    protected IActionResult RedirectWithError(string page, string message) => RedirectWithError(page, null, message);

    /// <summary>Перенаправляет на страницу с маршрутом и сообщением об ошибке.</summary>
    protected IActionResult RedirectWithError(string page, object? routeValues, string message)
    {
        TempData[ErrorKey] = message;
        return RedirectToPage(page, routeValues);
    }

    /// <summary>Разбирает результат команды: 404, отказ с пояснением или успех с сообщением.</summary>
    protected IActionResult Complete(CommandResult result, string page, object? routeValues, string successMessage)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.Status == CommandStatus.NotFound)
        {
            return NotFound();
        }

        if (result.Status == CommandStatus.InvalidState)
        {
            return RedirectWithError(page, routeValues, result.Error ?? "Действие отклонено.");
        }

        TempData[StatusKey] = successMessage;
        return RedirectToPage(page, routeValues);
    }
}
