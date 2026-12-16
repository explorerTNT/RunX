namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Данные страницы входа консоли: маркер защиты от подделки запроса, параметры запроса
/// авторизации для скрытых полей и состояние после отправки формы.
/// </summary>
/// <param name="RequestTokenField">Имя скрытого поля с маркером защиты от подделки запроса.</param>
/// <param name="RequestToken">Маркер защиты от подделки запроса.</param>
/// <param name="Parameters">Параметры запроса авторизации: возвращаются консоли скрытыми полями.</param>
/// <param name="Intent">Форма, к которой относится сообщение: <c>login</c>, <c>register</c> или пустая строка.</param>
/// <param name="Error">Сообщение об ошибке или null.</param>
/// <param name="Nickname">Введённый ник: возвращается в форму после ошибки.</param>
public sealed record AuthorizePageModel(
    string RequestTokenField,
    string RequestToken,
    IReadOnlyDictionary<string, string> Parameters,
    string Intent,
    string? Error,
    string Nickname)
{
    /// <summary>Значение вида отправки для формы входа.</summary>
    public const string SignInIntent = "login";

    /// <summary>Значение вида отправки для формы регистрации.</summary>
    public const string RegisterIntent = "register";

    /// <summary>Создаёт данные страницы для первого показа.</summary>
    public static AuthorizePageModel ForRequest(string requestTokenField, string requestToken, IReadOnlyDictionary<string, string> parameters)
    {
        ArgumentException.ThrowIfNullOrEmpty(requestTokenField);
        ArgumentException.ThrowIfNullOrEmpty(requestToken);
        ArgumentNullException.ThrowIfNull(parameters);
        return new AuthorizePageModel(requestTokenField, requestToken, parameters, string.Empty, null, string.Empty);
    }

    /// <summary>Возвращает данные с сообщением об ошибке отправленной формы.</summary>
    public AuthorizePageModel WithError(string intent, string? error, string? nickname) =>
        this with { Intent = intent, Error = error, Nickname = nickname ?? string.Empty };

    /// <summary>Адрес, на который отправляются формы. По умолчанию путь страницы входа.</summary>
    public string FormAction { get; init; } = AuthorizePage.FormAction;

    /// <summary>
    /// Возвращает данные с другим адресом отправки форм. Нужен, когда страница открыта по адресу,
    /// который разрешён браузером консоли: переход по адресу отправки должен остаться разрешённым.
    /// </summary>
    public AuthorizePageModel WithFormAction(string formAction)
    {
        ArgumentException.ThrowIfNullOrEmpty(formAction);
        return this with { FormAction = formAction };
    }
}
