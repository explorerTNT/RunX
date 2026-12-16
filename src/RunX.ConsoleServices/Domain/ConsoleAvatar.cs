namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Стандартный аватар аккаунта для консоли. RunX не хранит изображения пользователей:
/// все аккаунты получают один и тот же встроенный образ на сервере изображений BaaS.
/// Без действующего адреса консоль показывает ошибку 2124-7404 при добавлении аккаунта.
/// </summary>
public static class ConsoleAvatar
{
    /// <summary>Имя сервера изображений BaaS.</summary>
    public const string CdnHost = "cdn-image-e0d67c509fb203858ebcb2fe3f88c2aa.baas.nintendo.com";

    /// <summary>Корень адресов изображений.</summary>
    public const string BaseUrl = "https://" + CdnHost;

    /// <summary>Путь образца размером 256 пикселей: поле <c>thumbnailUrl</c>.</summary>
    public const string SmallPath = "/1/default";

    /// <summary>Путь образца размером 512 пикселей: поле <c>thumbnail2Url</c>.</summary>
    public const string LargePath = "/2/default";

    /// <summary>Размер малого образца в пикселях.</summary>
    public const int SmallSize = 256;

    /// <summary>Размер большого образца в пикселях.</summary>
    public const int LargeSize = 512;

    /// <summary>Адрес малого образца.</summary>
    public static string SmallUrl => BaseUrl + SmallPath;

    /// <summary>Адрес большого образца.</summary>
    public static string LargeUrl => BaseUrl + LargePath;

    /// <summary>Начало пути запросов малого образца на сервере изображений.</summary>
    public const string SmallRequestPath = "/1/";

    /// <summary>Начало пути запросов большого образца на сервере изображений.</summary>
    public const string LargeRequestPath = "/2/";
}
