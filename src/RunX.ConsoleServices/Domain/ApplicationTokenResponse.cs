namespace RunX.ConsoleServices.Domain;

/// <summary>Ответ на запрос токена приложения aauth.</summary>
/// <param name="ExpiresIn">Срок действия в секундах.</param>
/// <param name="ApplicationAuthToken">Токен приложения, JWT RS256.</param>
/// <param name="Settings">Настройки клиента: для почти всех приложений пусто.</param>
/// <param name="OnlinePlayPolicy">Политика онлайн-игры: <c>FREE</c>.</param>
public sealed record ApplicationTokenResponse(
    long ExpiresIn,
    string ApplicationAuthToken,
    IReadOnlyList<IReadOnlyDictionary<string, string>> Settings,
    string OnlinePlayPolicy);
