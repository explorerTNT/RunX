namespace RunX.Admin;

/// <summary>
/// Имена схемы аутентификации панели, cookie, роли и маршрутов, на которые ориентируется
/// библиотека. Все они живут под маршрутом <c>/admin</c>.
/// </summary>
public static class AdminAuthentication
{
    /// <summary>Схема аутентификации по cookie.</summary>
    public const string Scheme = "RunX.Admin.Cookies";

    /// <summary>Имя cookie входа.</summary>
    public const string CookieName = "RunX.Admin.Auth";

    /// <summary>Имя cookie с маркером antiforgery.</summary>
    public const string AntiforgeryCookieName = "RunX.Admin.Antiforgery";

    /// <summary>Имя cookie с кратким сообщением после действия.</summary>
    public const string TempDataCookieName = "RunX.Admin.TempData";

    /// <summary>Значение роли в claims, по которому работает политика авторизации.</summary>
    public const string RoleValue = "Administrator";

    /// <summary>Тип claim с отпечатком учётной записи: меняется при смене пароля.</summary>
    public const string StampClaimType = "runx:admin:stamp";

    /// <summary>Корневой маршрут панели.</summary>
    public const string RootPath = "/admin";

    /// <summary>Страница входа.</summary>
    public const string LoginPath = "/admin/login";

    /// <summary>Выход из панели.</summary>
    public const string LogoutPath = "/admin/logout";

    /// <summary>Префикс JSON-маршрутов: для них анонимный запрос получает 401, а не перенаправление.</summary>
    public const string ApiPathPrefix = "/admin/api/";

    /// <summary>Максимальная длина имени администратора.</summary>
    public const int MaxNameLength = 100;
}
