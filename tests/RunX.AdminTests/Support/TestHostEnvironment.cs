using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace RunX.AdminTests.Support;

/// <summary>
/// Окружение хоста для проверок адаптеров без запуска приложения: имя окружения задаётся тестом.
/// </summary>
internal sealed class TestHostEnvironment(string environmentName) : IHostEnvironment
{
    /// <inheritdoc />
    public string EnvironmentName { get; set; } = environmentName;

    /// <inheritdoc />
    public string ApplicationName { get; set; } = "RunX.AdminTests";

    /// <inheritdoc />
    public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

    /// <inheritdoc />
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}
