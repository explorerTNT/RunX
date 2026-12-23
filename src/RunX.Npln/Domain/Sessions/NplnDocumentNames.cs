namespace RunX.Npln.Domain.Sessions;

/// <summary>
/// Имена документов службы сессий. Коллекции и маркеры в них заданы SDK NPLN и игрой
/// (сняты с настоящих сеансов), поэтому здесь только распознавание, без придуманных имён.
/// </summary>
public static class NplnDocumentNames
{
    /// <summary>Документы станций: контактный блоб Pia каждого участника.</summary>
    public const string StationCollection = "docs/__pgn/All/__pus";

    /// <summary>Почтовые ящики: сюда остальные консоли пишут сигналы участнику.</summary>
    public const string StateCollection = "docs/__pgn/All/__stu";

    /// <summary>Сессии пользователей комнаты.</summary>
    public const string UserCollection = "docs/__us";

    /// <summary>Изменяемые данные комнаты: адрес, вместимость, свойства.</summary>
    public const string MutableDocument = "docs/__stg/All";

    public const string RefereeRequest = "@@RefereeRequest/";

    public const string RefereeReport = "@@RefereeReport/";

    public const string RefereeResult = "@@RefereeResult";

    public const string Profile = "@@Profile/";

    /// <summary>Документ станции, присутствия или сессии: сервер дополняет его своими полями.</summary>
    public static bool IsStation(string name) =>
        name.Contains("/__pus/", StringComparison.Ordinal)
        || name.Contains("/__us/", StringComparison.Ordinal)
        || name.EndsWith("/__gs/s", StringComparison.Ordinal);

    public static bool IsState(string name) => name.Contains("/__stu/", StringComparison.Ordinal);

    public static bool IsMutable(string name) => name.Contains("/__stg/", StringComparison.Ordinal);

    public static bool IsRoom(string name) => name.Contains("/__gs/", StringComparison.Ordinal);

    public static string RoomPart(string name) => NplnNames.LastSegment(name);

    /// <summary>Идентификатор сессии пользователя в конце имени, если последний сегмент на него похож.</summary>
    public static string SessionIdIn(string name)
    {
        var last = NplnNames.LastSegment(name);
        return last.Length >= 8 && last.Contains('-') ? last : string.Empty;
    }

    /// <summary>Владелец документа станции или присутствия: сегмент после __pus или __us.</summary>
    public static string? StationOwner(string name) => SegmentAfter(name, "__pus") ?? SegmentAfter(name, "__us");

    /// <summary>Слот игрока в документе судьи: сегмент после User.</summary>
    public static string? ReportOwner(string name) =>
        name.Contains(RefereeReport, StringComparison.Ordinal) || name.Contains(Profile, StringComparison.Ordinal)
            ? SegmentAfter(name, "User")
            : null;

    /// <summary>Вердикт судьи принадлежит серверу: игра его только читает.</summary>
    public static bool IsVerdict(string name) => name.Contains(RefereeResult, StringComparison.Ordinal);

    /// <summary>Идентификатор запроса или отчёта судьи: первый сегмент после маркера.</summary>
    public static string? VerdictId(string name)
    {
        var rest = AfterMarker(name);
        if (rest is null)
        {
            return null;
        }

        var end = rest.IndexOf('/');
        var id = end >= 0 ? rest[..end] : rest;
        return id.Length == 0 ? null : id;
    }

    /// <summary>Имя единого документа вердикта: префикс запроса, маркер результата и идентификатор.</summary>
    public static string VerdictName(string writtenName, string verdictId)
    {
        var marker = writtenName.IndexOf(RefereeRequest, StringComparison.Ordinal);
        if (marker < 0)
        {
            marker = writtenName.IndexOf(RefereeReport, StringComparison.Ordinal);
        }

        return writtenName[..marker] + RefereeResult + "/" + verdictId;
    }

    public static bool IsKickoff(string name) => name.Contains(Profile, StringComparison.Ordinal);

    private static string? AfterMarker(string name)
    {
        foreach (var marker in new[] { RefereeRequest, RefereeReport })
        {
            var index = name.IndexOf(marker, StringComparison.Ordinal);
            if (index >= 0)
            {
                return name[(index + marker.Length)..];
            }
        }

        return null;
    }

    private static string? SegmentAfter(string name, string segment)
    {
        var segments = name.Split('/');
        for (var index = 0; index < segments.Length - 1; index++)
        {
            if (segments[index] == segment && segments[index + 1].Length > 0)
            {
                return segments[index + 1];
            }
        }

        return null;
    }
}
