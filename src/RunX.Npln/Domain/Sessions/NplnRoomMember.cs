using Google.Protobuf;
using Nn.Npln.Common;
using Nn.Npln.Matchmaking.V1;

namespace RunX.Npln.Domain.Sessions;

/// <summary>
/// Участник комнаты: место игрока в сессии. У каждого участника своя сессия пользователя,
/// именем которой игра идентифицирует себя в документах.
/// </summary>
public sealed class NplnRoomMember
{
    public NplnRoomMember(string userSessionId, string userName, UserDefinition? definition, DateTimeOffset now)
    {
        UserSessionId = userSessionId;
        UserName = userName;
        JoinedAt = now;
        LastSeenAt = now;
        Adopt(definition);
    }

    public string UserSessionId { get; private set; }

    public string UserName { get; }

    public string Team { get; private set; } = string.Empty;

    /// <summary>Атрибуты, которые игра прислала в определении пользователя. Не меняются после сохранения.</summary>
    public MapValue? Attributes { get; private set; }

    public LatencyData? Latency { get; private set; }

    public DateTimeOffset JoinedAt { get; }

    /// <summary>Последняя активность: вход или SyncGameSession этого участника.</summary>
    public DateTimeOffset LastSeenAt { get; set; }

    public void Adopt(UserDefinition? definition)
    {
        if (definition is null)
        {
            return;
        }

        Team = definition.Team;
        Attributes = definition.Attributes;
        Latency = definition.LatencyData;
    }

    /// <summary>Повторный вход того же игрока: новая сессия пользователя и свежие атрибуты.</summary>
    public void Reenter(string userSessionId, UserDefinition? definition, DateTimeOffset now)
    {
        UserSessionId = userSessionId;
        Adopt(definition);
        LastSeenAt = now;
    }
}
