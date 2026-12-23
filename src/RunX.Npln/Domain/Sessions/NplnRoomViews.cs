using Google.Protobuf.WellKnownTypes;
using Nn.Npln.Matchmaking.V1;

namespace RunX.Npln.Domain.Sessions;

/// <summary>
/// Представление комнаты и её участников в сообщениях игры. Игра идентифицирует собственную
/// сессию по конкретному имени, поэтому здесь не бывает псевдонима users/current.
/// </summary>
public static class NplnRoomViews
{
    /// <summary>Пароль комнаты виден только участникам. Остальным игра получает пустое поле.</summary>
    public static GameSession Describe(NplnRoom room, string? viewer)
    {
        var session = new GameSession
        {
            Name = room.Name,
            MaxParticipantCount = room.MaxParticipants,
            CurrentParticipantCount = room.Members.Count,
            CanParticipate = room.CanParticipate,
            IsPublic = room.IsPublic,
            Password = viewer is not null && room.HasMember(viewer) ? room.Password : string.Empty,
            State = room.State,
            Host = room.Host,
            Port = room.Port,
            CreateTime = Timestamp.FromDateTimeOffset(room.CreatedAt),
            Properties = NplnValues.Copy(room.Properties),
        };
        foreach (var member in room.Members)
        {
            session.UserSessions.Add(Describe(room, member));
        }

        return session;
    }

    public static UserSession Describe(NplnRoom room, NplnRoomMember member) => new()
    {
        Name = NplnSessionNames.UserSession(room.Name, member.UserSessionId),
        User = NplnSessionNames.User(room.Tenant, member.UserName),
        LatencyData = member.Latency?.Clone(),
        CreateTime = Timestamp.FromDateTimeOffset(member.JoinedAt),
        State = UserSession.Types.State.Active,
        Team = member.Team,
        Attributes = member.Attributes is null ? null : NplnValues.Copy(member.Attributes),
    };

    /// <summary>Сессия игрока с токеном, если игра попросила его для этого игрока.</summary>
    public static MatchedUserSession Matched(NplnRoom room, NplnRoomMember member, string? token) => new()
    {
        UserDefinition = Definition(room, member),
        UserSession = NplnSessionNames.UserSession(room.Name, member.UserSessionId),
        MatchmakingIdToken = token ?? string.Empty,
    };

    public static UserDefinition Definition(NplnRoom room, NplnRoomMember member) => new()
    {
        User = NplnSessionNames.User(room.Tenant, member.UserName),
        Attributes = member.Attributes is null ? null : NplnValues.Copy(member.Attributes),
        LatencyData = member.Latency?.Clone(),
        Team = member.Team,
    };

    /// <summary>Определение игрока с конкретным именем и атрибутами из запроса.</summary>
    public static UserDefinition Definition(string tenant, string userName, UserDefinition? requested) => new()
    {
        User = NplnSessionNames.User(tenant, userName),
        Attributes = requested?.Attributes,
        LatencyData = requested?.LatencyData,
        Team = requested?.Team ?? string.Empty,
    };
}
