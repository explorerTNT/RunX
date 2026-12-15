namespace RunX.Admin;

/// <summary>
/// Настройки панели из секции <c>Admin</c> конфигурации. Секреты в репозиторий не попадают:
/// хеши паролей администраторов задаются в переменных окружения боевого окружения.
/// </summary>
public sealed record AdminOptions
{
    /// <summary>Имя секции конфигурации.</summary>
    public const string SectionName = "Admin";

    /// <summary>
    /// Демо-режим: загружает вымышленные данные и ничего не меняет в логике доступа.
    /// По умолчанию выключен.
    /// </summary>
    public bool DemoMode { get; init; }

    /// <summary>Администраторы панели: имя и закодированный хеш пароля.</summary>
    public AdministratorCredentials[] Administrators { get; init; } = [];

    /// <summary>Срок действия cookie входа. По умолчанию восемь часов.</summary>
    public TimeSpan SessionLifetime { get; init; } = TimeSpan.FromHours(8);

    /// <summary>Сколько попыток входа с одного адреса разрешено в минуту.</summary>
    public int LoginRequestsPerMinute { get; init; } = 10;

    /// <summary>Сколько запросов к страницам панели с одного адреса разрешено в минуту.</summary>
    public int PageRequestsPerMinute { get; init; } = 300;
}
