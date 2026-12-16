using System.Reflection;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Стандартный аватар, встроенный в сборку: один образ в двух размерах. Консоль
/// запрашивает его с сервера изображений BaaS; без изображения она показывает ошибку
/// 2124-7404 при добавлении аккаунта. Образ создан для RunX из простых фигур, без
/// внешних загрузок. Байты читаются один раз и остаются в памяти.
/// </summary>
public sealed class ConsoleAvatarImage
{
    private const string SmallResource = "avatar-256.jpg";
    private const string LargeResource = "avatar-512.jpg";

    private readonly Lazy<byte[]> _small;
    private readonly Lazy<byte[]> _large;

    /// <summary>Создаёт источник аватара из ресурсов сборки.</summary>
    public ConsoleAvatarImage()
    {
        _small = new Lazy<byte[]>(() => Read(SmallResource), LazyThreadSafetyMode.ExecutionAndPublication);
        _large = new Lazy<byte[]>(() => Read(LargeResource), LazyThreadSafetyMode.ExecutionAndPublication);
    }

    /// <summary>Образ размером 256 пикселей в JPEG.</summary>
    public ReadOnlyMemory<byte> Small => _small.Value;

    /// <summary>Образ размером 512 пикселей в JPEG.</summary>
    public ReadOnlyMemory<byte> Large => _large.Value;

    /// <summary>Тип содержимого ответа.</summary>
    public const string ContentType = "image/jpeg";

    private static byte[] Read(string name)
    {
        var assembly = typeof(ConsoleAvatarImage).Assembly;
        var resource = assembly.GetManifestResourceNames().SingleOrDefault(candidate => candidate.EndsWith('.' + name, StringComparison.Ordinal))
            ?? throw new InvalidOperationException($"В сборке нет встроенного изображения {name}.");
        using var stream = assembly.GetManifestResourceStream(resource)!;
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}
