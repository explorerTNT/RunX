using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Страница RunX на месте веб-приложений Nintendo, которые RunX не заменяет: магазина
/// и приложения Nintendo Switch Online (решение владельца проекта от 23 декабря 2026:
/// тестовые страницы RunX). Обычный HTML без сценариев и внешних ресурсов: браузер
/// консоли открывает только адреса из своего списка. Оформление и материалы Nintendo
/// не используются.
/// </summary>
public static class PlaceholderPage
{
    /// <summary>Тип содержимого страницы.</summary>
    public const string ContentType = "text/html; charset=utf-8";

    /// <summary>Имя сервера магазина в списке адресов браузера консоли.</summary>
    public const string ShopHost = "eshop.nintendo.net";

    /// <summary>Имя веб-приложения Nintendo Switch Online.</summary>
    public const string NsoHost = "lp1.nso.nintendo.net";

    /// <summary>
    /// Имя, на которое модуль заменяет адрес магазина в данных запуска: обычный http на имени
    /// вида <c>*.nintendo.com</c> разрешён списком адресов апплета магазина, а DNS консоли
    /// направляет его на сервер RunX.
    /// </summary>
    public const string ShopPageHost = "runx.nintendo.com";

    /// <summary>Имена серверов, на которых показывается страница.</summary>
    public static readonly string[] Hosts = [ShopHost, ShopPageHost, NsoHost];

    private const string About = "RunX Network: независимый проект, он не является продуктом Nintendo и не связан с Nintendo.";

    // Описание страницы для имени сервера: заголовок, название, абзацы.
    private static readonly IReadOnlyDictionary<string, (string Title, string Heading, string[] Paragraphs)> Pages =
        new Dictionary<string, (string, string, string[])>(StringComparer.Ordinal)
        {
            [ShopHost] = (
                "Магазин",
                "Магазин Nintendo в RunX не работает",
                [
                    "Покупки и загрузка игр через RunX не поддерживаются. Это тестовая страница RunX: она подтверждает, что запрос консоли дошёл до сервера RunX.",
                    "Домашние программы для консоли: https://hb-app.store/switch",
                ]),
            [NsoHost] = (
                "Nintendo Switch Online",
                "Приложение Nintendo Switch Online в RunX не работает",
                [
                    "Это тестовая страница RunX: она подтверждает, что запрос консоли дошёл до сервера RunX.",
                    "Подписка для игры онлайн через RunX не нужна: каждый аккаунт RunX считается с действующей подпиской.",
                ]),
        };

    private static readonly (string Title, string Heading, string[] Paragraphs) Generic =
        ("RunX", "Эта служба Nintendo в RunX не работает", ["Это тестовая страница RunX."]);

    /// <summary>Собирает страницу для имени сервера из заголовка <c>Host</c>.</summary>
    public static string Render(string host)
    {
        ArgumentNullException.ThrowIfNull(host);
        var page = Pages.GetValueOrDefault(host.Split(':')[0].Trim().ToLowerInvariant(), Generic);
        if (page.Equals(Generic) && string.Equals(host.Split(':')[0].Trim(), ShopPageHost, StringComparison.OrdinalIgnoreCase))
        {
            page = Pages[ShopHost];
        }

        var builder = new StringBuilder(1024);
        builder.Append("<!DOCTYPE html>\n<html lang=\"ru\">\n<head>\n<meta charset=\"utf-8\">\n");
        builder.Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n");
        builder.Append("<title>").Append(Escape(page.Title)).Append("</title>\n");
        builder.Append("<style>body{font-family:sans-serif;background:#1b1b1f;color:#fff;margin:0;padding:40px}");
        builder.Append("main{max-width:640px;margin:auto}h1{font-size:28px;color:#00c3e3}p{font-size:20px;line-height:1.5}</style>\n");
        builder.Append("</head>\n<body>\n<main>\n<h1>").Append(Escape(page.Heading)).Append("</h1>\n");
        foreach (var paragraph in page.Paragraphs)
        {
            builder.Append("<p>").Append(Escape(paragraph)).Append("</p>\n");
        }

        builder.Append("<p>").Append(Escape(About)).Append("</p>\n</main>\n</body>\n</html>\n");
        return builder.ToString();
    }

    private static string Escape(string text) => System.Net.WebUtility.HtmlEncode(text);
}
