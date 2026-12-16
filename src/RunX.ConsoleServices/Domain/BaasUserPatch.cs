using System.Text.Json;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Изменение пользователя консоли по запросу <c>PATCH /1.0.0/users/{id}</c>. Консоль
/// присылает либо JSON Merge Patch (объект с полями), либо JSON Patch (список операций
/// с путями); оба разбираются в плоские пути полей. null в Merge Patch и операция
/// <c>remove</c> удаляют поле. Служебные поля (идентификатор, аккаунты устройства,
/// связи, время) изменением не затрагиваются.
/// </summary>
public static class BaasUserPatch
{
    /// <summary>Наибольшее число полей, заданных консолью, у одного пользователя.</summary>
    public const int MaxAttributes = 64;

    /// <summary>Наибольшая длина одного сегмента пути в символах.</summary>
    public const int MaxSegmentLength = 64;

    /// <summary>Начало пути к полям, изменяемым консолью.</summary>
    public const string ExtrasPrefix = "extras/";

    /// <summary>Начало пути к настройкам приватности.</summary>
    public const string PermissionsPrefix = "permissions/";

    private static readonly HashSet<string> EditableRoots = new(StringComparer.Ordinal)
    {
        "nickname", "country", "birthday", "thumbnailUrl", "thumbnail2Url", "thumbnailUploadedAt",
    };

    private static readonly string[] EditablePrefixes = [ExtrasPrefix, PermissionsPrefix];

    /// <summary>Возвращает пользователя с полями, изменёнными запросом.</summary>
    /// <exception cref="FormatException">Тело не является изменением или содержит недопустимый путь.</exception>
    public static BaasUser Apply(BaasUser user, JsonElement patch, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(user);

        var attributes = new Dictionary<string, JsonElement>(user.Attributes, StringComparer.Ordinal);
        if (patch.ValueKind == JsonValueKind.Object)
        {
            ApplyMergePatch(string.Empty, patch, attributes);
        }
        else if (patch.ValueKind == JsonValueKind.Array)
        {
            ApplyOperations(patch, attributes);
        }
        else
        {
            throw new FormatException("Изменение пользователя должно быть объектом или списком операций.");
        }

        if (attributes.Count > MaxAttributes)
        {
            throw new FormatException("Слишком много полей в изменении пользователя.");
        }

        return user.WithAttributes(attributes, now);
    }

    // JSON Merge Patch: вложенные объекты раскрываются в пути, null удаляет поле.
    private static void ApplyMergePatch(string prefix, JsonElement element, Dictionary<string, JsonElement> attributes)
    {
        foreach (var property in element.EnumerateObject())
        {
            var path = prefix.Length == 0 ? property.Name : prefix + "/" + property.Name;
            switch (property.Value.ValueKind)
            {
                case JsonValueKind.Object:
                    ApplyMergePatch(path, property.Value, attributes);
                    break;
                case JsonValueKind.Null:
                    attributes.Remove(path);
                    break;
                default:
                    Set(attributes, path, property.Value);
                    break;
            }
        }
    }

    // JSON Patch (RFC 6902): операции add, replace и remove с путём в виде JSON Pointer.
    private static void ApplyOperations(JsonElement patch, Dictionary<string, JsonElement> attributes)
    {
        foreach (var operation in patch.EnumerateArray())
        {
            if (operation.ValueKind != JsonValueKind.Object)
            {
                throw new FormatException("Операция изменения должна быть объектом.");
            }

            var name = OptionalString(operation, "op");
            var pointer = OptionalString(operation, "path");
            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(pointer))
            {
                throw new FormatException("У операции изменения нет имени или пути.");
            }

            var path = FromPointer(pointer);
            switch (name)
            {
                case "add":
                case "replace":
                    if (!operation.TryGetProperty("value", out var value))
                    {
                        throw new FormatException("У операции изменения нет значения.");
                    }

                    if (value.ValueKind == JsonValueKind.Object)
                    {
                        ApplyMergePatch(path, value, attributes);
                    }
                    else
                    {
                        Set(attributes, path, value);
                    }

                    break;
                case "remove":
                    attributes.Remove(path);
                    break;
                default:
                    throw new FormatException("Неизвестная операция изменения.");
            }
        }
    }

    private static void Set(Dictionary<string, JsonElement> attributes, string path, JsonElement value)
    {
        var validated = ValidatePath(path);
        if (IsEditable(validated))
        {
            attributes[validated] = value.Clone();
        }
    }

    // Служебные поля не изменяются: их присылка молча игнорируется.
    private static bool IsEditable(string path) =>
        EditableRoots.Contains(path) || EditablePrefixes.Any(prefix => path.StartsWith(prefix, StringComparison.Ordinal));

    private static string FromPointer(string pointer)
    {
        if (!pointer.StartsWith('/'))
        {
            throw new FormatException("Путь операции должен начинаться с косой черты.");
        }

        return string.Join('/', pointer[1..].Split('/').Select(segment => segment.Replace("~1", "/").Replace("~0", "~")));
    }

    // Путь: сегменты из букв, цифр, знака подчёркивания, дефиса и двоеточия.
    private static string ValidatePath(string path)
    {
        if (path.Length is 0 or > MaxAttributes * 2
            || path.Split('/').Any(segment => segment.Length is 0 or > MaxSegmentLength || !segment.All(IsAllowed)))
        {
            throw new FormatException("Недопустимый путь поля в изменении пользователя.");
        }

        return path;
    }

    private static bool IsAllowed(char character) => char.IsAsciiLetterOrDigit(character) || character is '_' or '-' or ':';

    private static string? OptionalString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            return null;
        }

        if (value.ValueKind is JsonValueKind.Null)
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.String ? value.GetString() : throw new FormatException("Имя и путь операции должны быть строками.");
    }
}
