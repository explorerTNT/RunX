namespace RunX.ConsoleServicesTests.Support;

/// <summary>Временный каталог теста: создаётся при создании и удаляется при освобождении.</summary>
internal sealed class TemporaryDirectory : IDisposable
{
    /// <summary>Создаёт пустой каталог во временном каталоге системы.</summary>
    public TemporaryDirectory()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "runx-consoleservices-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    /// <summary>Путь к каталогу.</summary>
    public string Path { get; }

    /// <summary>Путь к файлу, собранному из частей, в каталоге.</summary>
    public string File(params string[] segments) => System.IO.Path.Combine([Path, .. segments]);

    /// <inheritdoc />
    public void Dispose()
    {
        if (Directory.Exists(Path))
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
