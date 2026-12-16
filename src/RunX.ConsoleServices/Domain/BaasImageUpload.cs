namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Загрузка изображения профиля (<c>POST /1.0.0/image_upload</c>). Консоль загружает
/// изображение Mii при привязке; RunX не хранит изображения пользователей, поэтому
/// содержимое проверяется на формат и отбрасывается, а в ответе консоль получает адрес
/// стандартного аватара.
/// </summary>
public static class BaasImageUpload
{
    /// <summary>Срок действия адреса изображения: не истекает.</summary>
    public const long UrlExpiresAt = 2147483647;

    /// <summary>Начальный маркер JPEG.</summary>
    private static readonly byte[] JpegStart = [0xFF, 0xD8];

    /// <summary>
    /// Проверяет, что содержимое является изображением JPEG в base64.
    /// </summary>
    /// <exception cref="FormatException">Содержимое не является base64 или JPEG.</exception>
    public static void Validate(string rawContent)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rawContent);

        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(rawContent);
        }
        catch (FormatException exception)
        {
            throw new FormatException("Изображение не является записью base64.", exception);
        }

        if (bytes.Length <= JpegStart.Length || !bytes.AsSpan(0, JpegStart.Length).SequenceEqual(JpegStart))
        {
            throw new FormatException("Изображение не является JPEG.");
        }
    }

    /// <summary>Собирает ответ о сохранённом изображении с адресом стандартного аватара.</summary>
    /// <param name="ownerId">Владелец изображения из запроса.</param>
    /// <param name="now">Время в секундах Unix.</param>
    public static IReadOnlyDictionary<string, object> Response(string ownerId, long now) =>
        new Dictionary<string, object>
        {
            ["id"] = "default",
            ["ownerId"] = ownerId,
            ["owner"] = new Dictionary<string, object> { ["id"] = ownerId },
            ["state"] = "STORED",
            ["content"] = new Dictionary<string, object>
            {
                ["id"] = "default",
                ["width"] = ConsoleAvatar.SmallSize,
                ["height"] = ConsoleAvatar.SmallSize,
                ["format"] = "jpg",
                ["url"] = ConsoleAvatar.SmallUrl,
                ["urlExpiresAt"] = UrlExpiresAt,
            },
            ["createdAt"] = now,
            ["updatedAt"] = now,
        };
}
