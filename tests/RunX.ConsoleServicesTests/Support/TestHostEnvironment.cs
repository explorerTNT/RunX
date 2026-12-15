using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace RunX.ConsoleServicesTests.Support;

/// <summary>
/// Окружение хоста для вызовов, которым окружение передаётся явно: имя окружения задаётся тестом.
/// </summary>
internal sealed class TestHostEnvironment(string environmentName) : IHostEnvironment
{
    /// <inheritdoc />
    public string EnvironmentName { get; set; } = environmentName;

    /// <inheritdoc />
    public string ApplicationName { get; set; } = "RunX.ConsoleServicesTests";

    /// <inheritdoc />
    public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

    /// <inheritdoc />
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}
