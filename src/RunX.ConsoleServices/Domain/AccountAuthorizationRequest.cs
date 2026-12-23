namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Запрос авторизации сервера аккаунтов: параметры, с которыми консоль открывает
/// страницу входа или запрашивает код по токену доступа (единый вход). Адрес возврата
/// допускается только схемой <c>nintendo://</c>: иначе страницей можно было бы
/// воспользоваться для перехода на сторонний адрес. Остальные параметры возвращаются
/// консоли скрытыми полями формы без изменений.
/// </summary>
public sealed record AccountAuthorizationRequest
{
    /// <summary>Поддерживаемый тип ответа: код авторизации.</summary>
    public const string CodeResponseType = "code";

    /// <summary>Поддерживаемый тип ответа для приложений: код токена сессии. Обрабатывается так же, как код авторизации.</summary>
    public const string SessionTokenCodeResponseType = "session_token_code";

    /// <summary>
    /// Гибридный тип ответа единого входа (так консоль спрашивает для магазина и лицензий):
    /// вместе с кодом в адресе возврата выдаётся идентификатор аккаунта.
    /// </summary>
    public const string CodeIdTokenResponseType = "code id_token";

    /// <summary>Единственная допустимая схема адреса возврата.</summary>
    public const string RedirectScheme = "nintendo://";

    /// <summary>Права, которые консоль запрашивает у страницы входа.</summary>
    public const string DefaultScope = "nx";

    /// <summary>Наибольшее число параметров запроса авторизации.</summary>
    public const int MaxParameters = 32;

    /// <summary>Наибольшая длина одного параметра в символах.</summary>
    public const int MaxParameterLength = 1024;

    private const int MaxRedirectLength = 2048;

    /// <summary>Имена, которые заняты полями формы: параметр запроса с таким именем не принимается.</summary>
    private static readonly HashSet<string> ReservedNames = new(StringComparer.Ordinal)
    {
        "action", "nickname", "password", "passwordRepeat", "__RequestVerificationToken",
    };

    /// <summary>Создаёт запрос авторизации.</summary>
    /// <param name="clientId">Идентификатор клиента OAuth.</param>
    /// <param name="redirectUri">Адрес возврата.</param>
    /// <param name="responseType">Тип ответа.</param>
    /// <param name="scope">Права.</param>
    /// <param name="state">Значение <c>state</c> или пустая строка.</param>
    /// <param name="nonce">Значение <c>nonce</c> или null.</param>
    /// <param name="parameters">Все параметры запроса для возврата в скрытых полях формы.</param>
    public AccountAuthorizationRequest(
        string clientId,
        string redirectUri,
        string responseType,
        string scope,
        string state,
        string? nonce,
        IReadOnlyDictionary<string, string> parameters)
    {
        ArgumentException.ThrowIfNullOrEmpty(clientId);
        ArgumentException.ThrowIfNullOrEmpty(redirectUri);
        ArgumentException.ThrowIfNullOrEmpty(responseType);
        ArgumentException.ThrowIfNullOrEmpty(scope);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(parameters);

        ClientId = clientId;
        RedirectUri = redirectUri;
        ResponseType = responseType;
        Scope = scope;
        State = state;
        Nonce = nonce;
        Parameters = parameters;
    }

    /// <summary>Идентификатор клиента OAuth.</summary>
    public string ClientId { get; }

    /// <summary>Адрес возврата.</summary>
    public string RedirectUri { get; }

    /// <summary>Тип ответа.</summary>
    public string ResponseType { get; }

    /// <summary>Права.</summary>
    public string Scope { get; }

    /// <summary>Значение <c>state</c> или пустая строка.</summary>
    public string State { get; }

    /// <summary>Значение <c>nonce</c> или null.</summary>
    public string? Nonce { get; }

    /// <summary>Все параметры запроса: возвращаются консоли скрытыми полями формы.</summary>
    public IReadOnlyDictionary<string, string> Parameters { get; }

    /// <summary>true, если вместе с кодом выдаётся идентификатор аккаунта (гибридный тип ответа).</summary>
    public bool ReturnsIdToken => ResponseType == CodeIdTokenResponseType;

    /// <summary>true, если имя занято полем формы входа и не может быть параметром запроса авторизации.</summary>
    public static bool IsFormField(string name) => ReservedNames.Contains(name);

    /// <summary>
    /// Проверяет параметры запроса страницы входа и создаёт запрос авторизации. Значения
    /// параметров в сообщение об ошибке не попадают.
    /// </summary>
    /// <exception cref="FormatException">Какой-то параметр отсутствует или недопустим.</exception>
    public static AccountAuthorizationRequest Parse(IEnumerable<KeyValuePair<string, string?>> parameters) =>
        ParseCore(parameters, requireResponseType: true);

    /// <summary>
    /// Проверяет параметры запроса по токену доступа (единый вход) и создаёт запрос
    /// авторизации. От <see cref="Parse"/> отличается только тем, что тип ответа может
    /// отсутствовать: тогда запрашивается код авторизации. Присланный иной тип отклоняется.
    /// </summary>
    /// <exception cref="FormatException">Какой-то параметр отсутствует или недопустим.</exception>
    public static AccountAuthorizationRequest ParseSingleSignOn(IEnumerable<KeyValuePair<string, string?>> parameters) =>
        ParseCore(parameters, requireResponseType: false);

    private static AccountAuthorizationRequest ParseCore(
        IEnumerable<KeyValuePair<string, string?>> parameters,
        bool requireResponseType)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in parameters)
        {
            var name = pair.Key;
            var value = pair.Value;
            if (string.IsNullOrEmpty(name)
                || name.Length > MaxParameterLength
                || ReservedNames.Contains(name)
                || value is null
                || value.Length > (name == "redirect_uri" ? MaxRedirectLength : MaxParameterLength)
                || !IsPrintable(value))
            {
                throw new FormatException("Недопустимый параметр запроса авторизации.");
            }

            values[name] = value;
        }

        if (values.Count > MaxParameters)
        {
            throw new FormatException("Слишком много параметров запроса авторизации.");
        }

        var redirect = Value(values, "redirect_uri");
        if (!redirect.StartsWith(RedirectScheme, StringComparison.OrdinalIgnoreCase))
        {
            throw new FormatException("Недопустимый адрес возврата.");
        }

        // Без типа ответа запрашивается код авторизации. Странице входа доступны код и код токена
        // сессии; единому входу ещё и гибридный ответ «код и идентификатор».
        var responseType = values.GetValueOrDefault("response_type") is { Length: > 0 } requested ? requested : CodeResponseType;
        var supported = responseType is CodeResponseType or SessionTokenCodeResponseType
            || (!requireResponseType && responseType == CodeIdTokenResponseType);
        if ((requireResponseType && !values.ContainsKey("response_type")) || !supported)
        {
            throw new FormatException("Неподдерживаемый тип ответа.");
        }

        return new AccountAuthorizationRequest(
            Value(values, "client_id"),
            redirect,
            responseType,
            values.GetValueOrDefault("scope") is { Length: > 0 } scope ? scope : DefaultScope,
            values.GetValueOrDefault("state") ?? string.Empty,
            values.GetValueOrDefault("nonce") is { Length: > 0 } nonce ? nonce : null,
            values);
    }

    private static string Value(Dictionary<string, string> values, string name) =>
        values.GetValueOrDefault(name) is { Length: > 0 } value ? value : throw new FormatException("В запросе авторизации не хватает параметра.");

    private static bool IsPrintable(string value) => value.All(character => character is >= (char)0x20 and <= (char)0x7E);
}
