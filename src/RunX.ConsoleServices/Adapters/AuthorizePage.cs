using System.Net;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Страница входа и регистрации аккаунта RunX для консоли: простой HTML без внешних
/// ресурсов и без файлов сценария. Формы защищены от подделки межсайтовых запросов
/// скрытым маркером, все параметры запроса авторизации возвращаются консоли скрытыми
/// полями без изменений. Значения экранируются: ники и параметры не попадают в разметку
/// как код.
/// </summary>
public static class AuthorizePage
{
    /// <summary>Тип содержимого страницы.</summary>
    public const string ContentType = "text/html; charset=utf-8";

    /// <summary>Адрес, на который отправляются обе формы.</summary>
    public const string FormAction = "/connect/1.0.0/authorize";

    /// <summary>Имя скрытого поля с видом отправки: <c>login</c> или <c>register</c>.</summary>
    public const string IntentField = "action";

    /// <summary>Наибольшая длина пароля, принимаемая формой.</summary>
    public const int MaxPasswordLength = 256;

    private const string Style = """
        body{margin:0;padding:24px;background:#12161f;color:#e8ecf3;font-family:system-ui,-apple-system,"Segoe UI",Roboto,sans-serif;font-size:20px;line-height:1.45}
        main{max-width:640px;margin:0 auto}
        h1{font-size:30px;margin:0 0 8px}
        h2{font-size:22px;margin:0 0 12px}
        p{margin:0 0 12px}
        .note{color:#aab4c5}
        .card{background:#1c2230;border:1px solid #2c3447;border-radius:12px;padding:20px;margin:0 0 20px}
        label{display:block;margin:0 0 6px;font-weight:600}
        input{display:block;width:100%;box-sizing:border-box;margin:0 0 14px;padding:12px;border:1px solid #3a4459;border-radius:8px;background:#12161f;color:#e8ecf3;font-size:20px}
        button{padding:12px 24px;border:0;border-radius:8px;background:#2f7cf6;color:#fff;font-size:20px;font-weight:600}
        .error{background:#3a1c22;border:1px solid #a33;color:#ffd9dd;border-radius:8px;padding:12px;margin:0 0 14px}
        """;

    /// <summary>Собирает страницу с формами входа и регистрации.</summary>
    /// <param name="model">Данные формы.</param>
    public static string Render(AuthorizePageModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        var hiddenParameters = Hidden((model.RequestTokenField, model.RequestToken))
            + string.Concat(model.Parameters.Select(parameter => Hidden((parameter.Key, parameter.Value))));
        var login = Form("Вход", AuthorizePageModel.SignInIntent, hiddenParameters + Hidden((IntentField, AuthorizePageModel.SignInIntent)), model, false);
        var register = Form(
            "Регистрация",
            AuthorizePageModel.RegisterIntent,
            hiddenParameters + Hidden((IntentField, AuthorizePageModel.RegisterIntent)),
            model,
            true);
        return "<!DOCTYPE html><html lang=\"ru\"><head><meta charset=\"utf-8\">"
            + "<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">"
            + "<title>Вход в аккаунт RunX</title><style>" + Style + "</style></head><body><main>"
            + "<h1>Вход в аккаунт RunX</h1>"
            + "<p class=\"note\">Войдите в аккаунт RunX, чтобы привязать его к консоли. "
            + "Учётные данные Nintendo не запрашиваются и не используются.</p>"
            + login + register + "</main></body></html>";
    }

    /// <summary>Собирает страницу с сообщением об ошибке запроса.</summary>
    public static string RenderError(string message)
    {
        ArgumentException.ThrowIfNullOrEmpty(message);
        return "<!DOCTYPE html><html lang=\"ru\"><head><meta charset=\"utf-8\">"
            + "<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">"
            + "<title>Запрос не принят</title><style>" + Style + "</style></head><body><main>"
            + "<h1>Запрос не принят</h1><div class=\"error\" role=\"alert\">" + WebUtility.HtmlEncode(message) + "</div>"
            + "<p class=\"note\">Вернитесь на консоль и повторите привязку аккаунта.</p>"
            + "</main></body></html>";
    }

    private static string Form(string title, string intent, string hidden, AuthorizePageModel model, bool registration)
    {
        var error = model.Error is not null && model.Intent == intent
            ? "<div class=\"error\" role=\"alert\">" + WebUtility.HtmlEncode(model.Error) + "</div>"
            : string.Empty;
        var repeat = registration
            ? "<label for=\"register-repeat\">Повтор пароля</label>"
                + "<input id=\"register-repeat\" name=\"passwordRepeat\" type=\"password\" maxlength=\"256\" autocomplete=\"new-password\" required>"
            : string.Empty;
        return "<section class=\"card\"><h2>" + title + "</h2>" + error
            + "<form method=\"post\" action=\"" + WebUtility.HtmlEncode(model.FormAction) + "\">" + hidden
            + "<label for=\"" + intent + "-nickname\">Ник</label>"
            + "<input id=\"" + intent + "-nickname\" name=\"nickname\" value=\"" + WebUtility.HtmlEncode(model.Nickname)
            + "\" maxlength=\"16\" autocomplete=\"username\" required>"
            + "<label for=\"" + intent + "-password\">Пароль</label>"
            + "<input id=\"" + intent + "-password\" name=\"password\" type=\"password\" maxlength=\"256\" autocomplete=\""
            + (registration ? "new-password" : "current-password") + "\" required>"
            + repeat
            + "<button type=\"submit\">" + (registration ? "Создать аккаунт" : "Войти") + "</button>"
            + "</form></section>";
    }

    // Скрытое поле: имя и значение экранируются, поэтому параметр запроса не может добавить разметку.
    private static string Hidden((string Name, string Value) field) =>
        "<input type=\"hidden\" name=\"" + WebUtility.HtmlEncode(field.Name) + "\" value=\"" + WebUtility.HtmlEncode(field.Value) + "\">";
}
