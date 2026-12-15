namespace RunX.Admin;

/// <summary>Политика авторизации страниц панели.</summary>
public static class AdminAuthorization
{
    /// <summary>Имя политики: прошедший вход администратор с ролью из конфигурации.</summary>
    public const string PolicyName = "RunXAdmin";

    /// <summary>Папка Razor Pages, к которой применяется политика по умолчанию.</summary>
    public const string PagesFolder = "/Admin";
}
