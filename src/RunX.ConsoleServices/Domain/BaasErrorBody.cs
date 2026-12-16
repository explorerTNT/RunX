using System.Text.Json.Serialization;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Тело ошибки сервера аккаунтов консоли в формате настоящего сервера. Консоль различает
/// ошибки по коду <c>errorCode</c>, поэтому недопустимые параметры, неизвестный аккаунт
/// устройства и отсутствие ресурса получают разные коды.
/// </summary>
/// <param name="Type">Адрес описания ошибки: <c>https://baas.nintendo.com/errors/1.0.0/{status}/{errorCode}</c>.</param>
/// <param name="Title">Заголовок ошибки.</param>
/// <param name="Status">Код состояния HTTP.</param>
/// <param name="ErrorCode">Код ошибки.</param>
/// <param name="Detail">Пояснение без значений из запроса.</param>
/// <param name="Instance">Путь запроса, к которому относится ошибка.</param>
public sealed record BaasErrorBody(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("status")] int Status,
    [property: JsonPropertyName("errorCode")] string ErrorCode,
    [property: JsonPropertyName("detail")] string Detail,
    [property: JsonPropertyName("instance")] string Instance)
{
    /// <summary>Корень адресов описаний ошибок.</summary>
    public const string TypeBaseUrl = "https://baas.nintendo.com/errors/1.0.0";

    /// <summary>Некорректный параметр запроса (400).</summary>
    public const string InvalidParams = "invalid_params";

    /// <summary>Неизвестный аккаунт устройства или неверный пароль (400).</summary>
    public const string InvalidDeviceAccount = "invalid_device_account";

    /// <summary>Токен приложения не разбирается (400).</summary>
    public const string InvalidApplicationToken = "invalid_ndas_app_authn_token";

    /// <summary>Неподдерживаемый поставщик учётной записи (400).</summary>
    public const string InvalidIdp = "invalid_idp";

    /// <summary>Токен учётной записи поставщика недействителен (400).</summary>
    public const string InvalidIdpAccount = "invalid_idp_account";

    /// <summary>Пользователь не найден (404).</summary>
    public const string ResourceNotFound = "resource_is_not_found";

    /// <summary>Аккаунт устройства недоступен: аккаунт RunX отключён или удалён (403).</summary>
    public const string UnavailableDeviceAccount = "unavailable_device_account";

    /// <summary>Ошибка запроса к некорректным параметрам.</summary>
    public static BaasErrorBody InvalidParameters(string instance) => new(400, InvalidParams, "Invalid Params", "invalid params", instance);

    /// <summary>Ошибка запроса с неизвестным аккаунтом устройства.</summary>
    public static BaasErrorBody UnknownDeviceAccount(string instance) =>
        new(400, InvalidDeviceAccount, "Invalid Device Account", "Device Account's id or password is invalid", instance);

    /// <summary>Ошибка запроса с токеном приложения, который не разбирается.</summary>
    public static BaasErrorBody BadApplicationToken(string instance) =>
        new(400, InvalidApplicationToken, "Invalid NDAS App AuthN Token", string.Empty, instance);

    /// <summary>Ошибка запроса с неподдерживаемым поставщиком учётной записи.</summary>
    public static BaasErrorBody BadIdentityProvider(string instance) => new(400, InvalidIdp, "Invalid IdP", string.Empty, instance);

    /// <summary>Ошибка запроса с недействительным токеном учётной записи поставщика.</summary>
    public static BaasErrorBody BadProviderAccount(string instance) =>
        new(400, InvalidIdpAccount, "Invalid IdP Account", "IdP account is invalid", instance);

    /// <summary>Ошибка запроса к отсутствующему ресурсу.</summary>
    public static BaasErrorBody NotFound(string instance) =>
        new(404, ResourceNotFound, "Specified resource is not found", "Resource is not found", instance);

    /// <summary>Ошибка запроса к аккаунту устройства, чей аккаунт RunX недоступен.</summary>
    public static BaasErrorBody AccountUnavailable(string instance) =>
        new(403, UnavailableDeviceAccount, "Unavailable Device Account", "Device Account is unavailable", instance);

    private BaasErrorBody(int status, string code, string title, string detail, string instance)
        : this($"{TypeBaseUrl}/{status}/{code}", title, status, code, detail, instance)
    {
    }
}
