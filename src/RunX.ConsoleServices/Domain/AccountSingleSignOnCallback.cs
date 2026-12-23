namespace RunX.ConsoleServices.Domain;

/// <summary>Вид адреса возврата в ответе единого входа.</summary>
public enum AccountRedirectForm : byte
{
    /// <summary>Параметры во фрагменте после решётки: код, идентификатор, состояние.</summary>
    Fragment,

    /// <summary>Параметры в строке запроса: код, идентификатор, состояние, состояние сеанса.</summary>
    Query,
}

/// <summary>
/// Адрес возврата единого входа: ответ 302 на запрос кода по токену доступа. Какой вид
/// адреса разбирает консоль, в открытых описаниях не сказано. Поток входа в аккаунт
/// заканчивается переходом с параметрами во фрагменте, поэтому фрагмент считается основным
/// видом. Для проверки на консоли каждому клиенту назначен свой вид: после проверки
/// остаётся один, принятый консолью (обмен кода этим клиентом виден в журнале хоста).
/// </summary>
public static class AccountSingleSignOnCallback
{
    /// <summary>Клиент магазина (NxShop) из открытой таблицы клиентов консоли.</summary>
    public const string ShopClientId = "e56201e414c97a10";

    /// <summary>Клиент лицензий (NxELicense).</summary>
    public const string LicenseClientId = "48d6d1f020427ad7";

    /// <summary>Клиент приложения Nintendo Switch Online (NxLHub).</summary>
    public const string NsoClientId = "f4e5f2f3e022208b";

    private const string QueryClientId = NsoClientId;

    /// <summary>Возвращает вид адреса возврата для клиента.</summary>
    public static AccountRedirectForm FormOf(string clientId)
    {
        ArgumentException.ThrowIfNullOrEmpty(clientId);
        return clientId == QueryClientId ? AccountRedirectForm.Query : AccountRedirectForm.Fragment;
    }

    /// <summary>Собирает адрес возврата для клиента кода.</summary>
    /// <param name="code">Выданный код авторизации.</param>
    /// <param name="codeValue">Значение кода.</param>
    /// <param name="idToken">Идентификатор аккаунта гибридного ответа или null.</param>
    public static string Location(AuthorizationCode code, string codeValue, string? idToken)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentException.ThrowIfNullOrEmpty(codeValue);

        var parameters = "code=" + Uri.EscapeDataString(codeValue)
            + (idToken is null ? string.Empty : "&id_token=" + Uri.EscapeDataString(idToken))
            + (code.State.Length > 0 ? "&state=" + Uri.EscapeDataString(code.State) : string.Empty);
        if (code.Subject.ClientId == QueryClientId)
        {
            parameters += "&session_state=" + Uri.EscapeDataString(code.SessionState);
            return code.RedirectUri + (code.RedirectUri.Contains('?') ? "&" : "?") + parameters;
        }

        return code.RedirectUri + "#" + parameters;
    }
}
