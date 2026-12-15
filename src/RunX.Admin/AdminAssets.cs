using Microsoft.Extensions.FileProviders;

namespace RunX.Admin;

/// <summary>
/// Статические файлы панели (CSS и JavaScript), встроенные в сборку. Панель раздаёт их сама
/// по маршруту <see cref="RequestPath"/>, поэтому внешний CDN не нужен.
/// </summary>
public static class AdminAssets
{
    /// <summary>Маршрут, по которому отдаются встроенные файлы.</summary>
    public const string RequestPath = "/admin/static";

    /// <summary>Путь к таблице стилей.</summary>
    public const string StyleSheetPath = "/admin/static/admin.css";

    /// <summary>Путь к сценарию.</summary>
    public const string JavaScriptPath = "/admin/static/admin.js";

    /// <summary>
    /// Папка внутри сборки, куда вложены файлы, с префиксом пространства имён сборки:
    /// имена ресурсов начинаются с <c>RunX.Admin.wwwroot.admin.</c>.
    /// </summary>
    public const string EmbeddedFolder = "wwwroot/admin";

    /// <summary>
    /// Создаёт поставщик файлов, читающий встроенные ресурсы сборки. Файл
    /// <c>admin.css</c> лежит в ресурсе <c>RunX.Admin.wwwroot.admin.admin.css</c>.
    /// </summary>
    public static IFileProvider CreateFileProvider() =>
        new EmbeddedFileProvider(typeof(AdminAssets).Assembly, typeof(AdminAssets).Namespace + "." + EmbeddedFolder.Replace('/', '.'));
}
