namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Адрес возврата консоли с кодом авторизации: значение заголовка <c>Location</c> после входа
/// или регистрации на странице входа.
/// </summary>
public static class AccountCallback
{
    /// <summary>
    /// Собирает адрес возврата. Код уходит в него дважды: в строке запроса и во фрагменте. Какой из них
    /// разбирает апплет консоли, по открытым данным не выяснено. Адрес собирается как строка без
    /// разбора: класс <see cref="Uri"/> нормализует неизвестную схему и добавляет косую черту
    /// к адресу консоли. В гибридном ответе следом за кодом идёт идентификатор аккаунта.
    /// </summary>
    public static string Location(AuthorizationCode code, string codeValue, string? idToken = null)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentException.ThrowIfNullOrEmpty(codeValue);

        var query = "code=" + Uri.EscapeDataString(codeValue)
            + (idToken is null ? string.Empty : "&id_token=" + Uri.EscapeDataString(idToken))
            + (code.State.Length > 0 ? "&state=" + Uri.EscapeDataString(code.State) : string.Empty)
            + "&session_state=" + Uri.EscapeDataString(code.SessionState);
        var separator = code.RedirectUri.Contains('?') ? "&" : "?";
        return code.RedirectUri + separator + query + "#" + query;
    }
}
