namespace RunX.UnitTests.Support.ConsoleServices;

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

    /// <summary>Путь к файлу с именем <paramref name="name"/> в каталоге.</summary>
    public string File(string name) => System.IO.Path.Combine(Path, name);

    /// <inheritdoc />
    public void Dispose()
    {
        if (Directory.Exists(Path))
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
