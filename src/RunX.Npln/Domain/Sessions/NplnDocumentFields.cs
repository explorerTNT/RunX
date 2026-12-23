using System.Security.Cryptography;
using System.Text;
using Google.Protobuf;
using Nn.Npln.Common;

namespace RunX.Npln.Domain.Sessions;

/// <summary>
/// Документы, которые служба сессий собирает сама из комнаты. Их имена и поля заданы SDK:
/// сессия пользователя (uid, ussid, ucsid, upcsid, pgn, st, tn, att, ltc), состояние участника
/// (suid, susid, sussid, suscid, pl), изменяемые данные комнаты и документы docs/__gs/{f,m,r,n,ck}.
/// Частичная запись игры накладывается на синтез, а не затирает его.
/// </summary>
public static class NplnDocumentFields
{
    /// <summary>Документ станции или сессии пользователя без записи игры: ранг и поля принадлежности выдаёт сервер.</summary>
    public static MapValue Station(NplnRoomConnection? connection)
    {
        var rank = connection is { Rank: > 0 } ? connection.Rank : 1;
        var attributes = new MapValue();
        if (connection?.Attributes is not null)
        {
            attributes.Fields.Add(connection.Attributes.Fields);
        }

        return new MapValue
        {
            Fields =
            {
                ["uid"] = NplnValues.Text(connection?.UserName ?? string.Empty),
                ["ussid"] = NplnValues.Number(rank),
                ["ucsid"] = NplnValues.Number(rank),
                ["upcsid"] = NplnValues.Number(rank),
                ["pgn"] = NplnValues.Text("All"),
                ["st"] = NplnValues.Number(2),
                ["tn"] = NplnValues.Text(connection?.Team ?? string.Empty),
                ["att"] = NplnValues.Map(attributes.Fields),
                ["ltc"] = NplnValues.EmptyMap(),
            },
        };
    }

    /// <summary>Запись станции с серверными полями поверх неё: чужая консоль никогда не видит временные идентификаторы (upcsid = 0).</summary>
    public static MapValue OverlayStation(NplnRoom room, string userSessionId, MapValue stored)
    {
        if (!room.Connections.TryGetValue(userSessionId, out var connection))
        {
            return stored;
        }

        var merged = NplnValues.Merge(Station(connection), stored);
        if (NplnValues.TextOf(merged, "uid").Length == 0)
        {
            merged.Fields["uid"] = NplnValues.Text(connection.UserName);
        }

        if (connection.Attributes is { Fields.Count: > 0 } && NplnValues.MapOf(merged, "att") is not { Fields.Count: > 0 })
        {
            merged.Fields["att"] = NplnValues.Map(connection.Attributes.Fields);
        }

        if (connection.Rank > 0)
        {
            foreach (var key in new[] { "ussid", "ucsid", "upcsid" })
            {
                merged.Fields[key] = NplnValues.Number(connection.Rank);
            }
        }

        return merged;
    }

    /// <summary>Состояние участника: его почтовый ящик. Пока никто не писал, полезная нагрузка пуста.</summary>
    public static MapValue UserState(NplnRoomConnection? connection, string userSessionId) => new()
    {
        Fields =
        {
            ["suid"] = NplnValues.Text(connection?.UserName ?? string.Empty),
            ["susid"] = NplnValues.Text(userSessionId),
            ["sussid"] = NplnValues.Number(1),
            ["suscid"] = NplnValues.Number(1),
            ["pl"] = NplnValues.Bytes(ByteString.Empty),
        },
    };

    /// <summary>Изменяемые данные комнаты. Адрес и порт в ней игра берёт для подключения к службе сессий.</summary>
    public static MapValue MutableData(NplnRoom room) => new()
    {
        Fields =
        {
            ["gsid"] = NplnValues.Text(room.Id),
            ["addr"] = NplnValues.Text(room.Host),
            ["p"] = NplnValues.Number(room.Port),
            ["mcn"] = NplnValues.Text(ConfigName(room)),
            ["maxu"] = NplnValues.Number(room.MaxParticipants),
            ["rs"] = NplnValues.Map(new Dictionary<string, Value>
            {
                ["cp"] = NplnValues.Flag(room.CanParticipate),
                ["ip"] = NplnValues.Flag(room.IsPublic && room.Password.Length == 0),
                ["pw"] = NplnValues.Text(room.Password),
                ["ebf"] = NplnValues.Flag(false),
                ["bfmin"] = NplnValues.Number(1),
                ["bfmax"] = NplnValues.Number(room.MaxParticipants),
                ["prp"] = NplnValues.Map(room.Properties.Fields),
            }),
        },
    };

    /// <summary>
    /// Документ комнаты docs/__gs/{f,m,r,n,ck}: адресный блок, настройки, счётчики, срок и ключ пароля.
    /// null для неизвестного имени. Запись игры накладывается на серверные поля, причём свойства
    /// комнаты остаются главнее частичной записи.
    /// </summary>
    public static MapValue? RoomSettings(NplnRoom room, string part, MapValue? stored, DateTimeOffset now)
    {
        MapValue? basis = part switch
        {
            "f" => new MapValue
            {
                Fields =
                {
                    ["addr"] = NplnValues.Text(room.Host),
                    ["gsid"] = NplnValues.Text(room.Id),
                    ["maxu"] = NplnValues.Number(room.MaxParticipants),
                    ["mcn"] = NplnValues.Text(ConfigName(room)),
                    ["p"] = NplnValues.Number(room.Port),
                    ["rs"] = NplnValues.Bytes(ByteString.CopyFrom(SHA256.HashData(Encoding.UTF8.GetBytes("runx-gs-rs:" + room.Id)))),
                    ["tid"] = NplnValues.Text(room.TenantId),
                },
            },
            "m" or "s" => Settings(room),
            "r" => new MapValue
            {
                Fields =
                {
                    ["ipc"] = NplnValues.Number(Math.Max(1, room.Connections.Count)),
                    ["dpc"] = NplnValues.Number(0),
                },
            },
            "n" => new MapValue
            {
                Fields =
                {
                    ["etn"] = NplnValues.Flag(false),
                    ["ett"] = NplnValues.Moment(now.AddHours(24)),
                },
            },
            "ck" => new MapValue { Fields = { ["k"] = NplnValues.Text(room.Password) } },
            _ => null,
        };
        if (basis is null)
        {
            return stored;
        }

        var merged = NplnValues.Merge(basis, stored);
        if (NplnValues.MapOf(basis, "prp") is { } session && NplnValues.MapOf(stored, "prp") is { } partial)
        {
            merged.Fields["prp"] = NplnValues.Map(NplnValues.Merge(partial, session).Fields);
        }

        return merged;
    }

    private static MapValue Settings(NplnRoom room) => new()
    {
        Fields =
        {
            ["bfmax"] = NplnValues.Number(Math.Max(1, room.MaxParticipants - 3)),
            ["bfmin"] = NplnValues.Number(1),
            ["cp"] = NplnValues.Flag(room.CanParticipate),
            ["ebf"] = NplnValues.Flag(false),
            ["ip"] = NplnValues.Flag(room.IsPublic),
            ["pw"] = NplnValues.Text(room.Password),
            ["prp"] = NplnValues.Map(room.Properties.Fields),
        },
    };

    private static string ConfigName(NplnRoom room) =>
        NplnValues.TextOf(room.Properties, NplnRoomRules.BaseConfigName) is { Length: > 0 } named ? named : room.ConfigName;
}
