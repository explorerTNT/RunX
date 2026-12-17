using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RunX.Admin.Domain;
using RunX.Admin.Ports;

namespace RunX.Admin.Pages.Admin.Console;

/// <summary>
/// Выдача кода привязки консоли для аккаунта RunX. Код показывается один раз в ответе
/// на выдачу: администратор передаёт его владельцу аккаунта, тот записывает код в файл
/// модуля консоли. Значение кода в аудит и журнал не пишется, записываются ник и срок.
/// Без подключённых служб консоли страница объясняет, что выдача недоступна.
/// </summary>
public sealed class IndexModel(IConsoleLinkCodes linkCodes, IAuditLog audit, IAdminClock clock) : AdminPageModel
{
    /// <summary>Наибольшая длина ника в форме.</summary>
    public const int MaxNicknameLength = 16;

    /// <summary>Ник из формы: возвращается в форму после ошибки.</summary>
    [BindProperty]
    public string Nickname { get; set; } = string.Empty;

    /// <summary>Выдача кодов доступна: службы консоли подключены.</summary>
    public bool Available => linkCodes.IsAvailable;

    /// <summary>Выданный код или null.</summary>
    public ConsoleLinkCode? LinkCode { get; private set; }

    /// <summary>Сообщение об ошибке или null.</summary>
    public string? Error { get; private set; }

    /// <summary>Показывает форму выдачи.</summary>
    public void OnGet()
    {
    }

    /// <summary>Выдаёт код для активного аккаунта RunX и записывает выдачу в аудит.</summary>
    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        Nickname = Nickname.Trim();

        if (!Available)
        {
            Error = "Службы консоли не подключены к этому серверу: выдача кодов недоступна.";
            return Page();
        }

        if (Nickname.Length is 0 or > MaxNicknameLength)
        {
            Error = "Укажите ник аккаунта RunX: от 3 до 16 латинских букв, цифр или знаков подчёркивания.";
            return Page();
        }

        LinkCode = await linkCodes.IssueAsync(Nickname, cancellationToken);
        if (LinkCode is null)
        {
            Error = $"Активный аккаунт RunX с ником «{Nickname}» не найден.";
            return Page();
        }

        // Код в аудит не пишется: это секрет аккаунта, как пароль.
        await audit.RecordAsync(
            AuditEntry.Pending(
                clock.UtcNow,
                Actor,
                AdminActions.IssueConsoleLinkCode,
                AuditTarget.Console,
                LinkCode.Nickname,
                $"Выдан код привязки, действует до {LinkCode.ExpiresAt:O}."),
            cancellationToken);
        return Page();
    }
}
