namespace RunX.Npln.Domain.Content;

/// <summary>
/// Право игрока менять запись хранилища. Документ принадлежит игроку, которого путь называет
/// сегментом users/{id}; публикация площади названа идентификатором UUID, и её владельцем становится
/// первый записавший. Читать можно всё: шкафчики площади открыты всем.
/// </summary>
public static class NplnDocumentAccess
{
    private const string UserSegment = "users";
    private const string UserPrefix = "u-";

    /// <summary>Все игроки, которых путь называет сегментами users/{id}: от пути зависит, кто вправе менять запись.</summary>
    public static IReadOnlyList<string> UsersOf(string path)
    {
        var segments = path.Split('/');
        List<string> users = [];
        for (var index = 0; index + 1 < segments.Length; index++)
        {
            if (segments[index] == UserSegment && segments[index + 1].StartsWith(UserPrefix, StringComparison.Ordinal))
            {
                users.Add(segments[index + 1]);
            }
        }

        return users;
    }

    /// <summary>Первый игрок, которого путь называет сегментом users/{id}: ему принадлежат вложения пути.</summary>
    public static string? UserOf(string path)
    {
        var users = UsersOf(path);
        return users.Count == 0 ? null : users[0];
    }

    /// <summary>Право менять запись: путь называет только вызывающего игрока, а публикация площади записана на него.</summary>
    public static bool Owns(string caller, string path, NplnDocumentEntry entry)
    {
        if (UsersOf(path).Any(user => user != caller))
        {
            return false;
        }

        if (!NplnContentPaths.IsPlazaPost(path))
        {
            return true;
        }

        return entry.Owner is not null ? entry.Owner == caller : entry.IsEmpty;
    }

    /// <summary>
    /// Право менять вложение: только в свой документ, названный сегментом users/{caller},
    /// или в свою публикацию площади. Публикация без владельца достаётся первому записавшему,
    /// если ему разрешено записаться владельцем.
    /// </summary>
    public static bool OwnsAttachment(string caller, string path, NplnDocumentEntry entry, bool mayClaim)
    {
        if (NplnContentPaths.IsPlazaPost(path))
        {
            if (entry.Owner is not null)
            {
                return entry.Owner == caller;
            }

            return mayClaim && entry.IsEmpty;
        }

        return UserOf(path) == caller && Owns(caller, path, entry);
    }

    /// <summary>Записывает вызывающего владельцем публикации площади, у которой владельца ещё нет.</summary>
    public static NplnDocumentEntry Claim(string caller, string path, NplnDocumentEntry entry) =>
        entry.Owner is null && NplnContentPaths.IsPlazaPost(path) ? entry with { Owner = caller } : entry;
}
