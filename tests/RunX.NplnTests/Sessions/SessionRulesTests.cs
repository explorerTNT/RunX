using System.Security.Cryptography;
using System.Buffers.Text;
using System.Text;
using Google.Protobuf;
using Nn.Npln.Common;
using Nn.Npln.Matchmaking.V1;
using RunX.Npln.Adapters.Sessions;
using RunX.Npln.Domain;
using RunX.Npln.Domain.Sessions;
using RunX.Npln.Ports.Sessions;

namespace RunX.NplnTests.Sessions;

/// <summary>Чистые правила группы без сервера: имена ресурсов, сопоставление свойств, команды судьи и учётные данные TURN.</summary>
public sealed class SessionRulesTests
{
    [Fact]
    public void ResourceNames_AreBuiltUnderTheTenant_AndParsedBack()
    {
        const string tenant = "tenants/t-dce9377b-lp1";
        Assert.Equal(tenant + "/gameSessions/g", NplnSessionNames.GameSession(tenant, "g"));
        Assert.Equal(tenant + "/gameSessions/g/userSessions/u", NplnSessionNames.UserSession(tenant + "/gameSessions/g", "u"));
        Assert.Equal(tenant + "/matchmakingConfigs/c", NplnSessionNames.MatchmakingConfig(tenant, "c"));
        Assert.Equal(tenant + "/GameSessionShortAliases/ABCDEF", NplnSessionNames.ShortAlias(tenant, "ABCDEF"));
        Assert.Equal(tenant + "/iceServerSets/static", NplnSessionNames.IceServerSet(tenant, "static"));
        Assert.Equal(tenant + "/latencyMeasurementServers/eu-01-udp", NplnSessionNames.LatencyServer(tenant, "eu-01-udp"));

        // Игра называет тенант псевдонимом: псевдоним заменяется настоящим тенантом.
        Assert.Equal(tenant, NplnNames.ResolveTenant(NplnNames.CurrentTenant, NplnTenant.Splatoon3));
        Assert.Equal(tenant, NplnNames.ResolveTenant(string.Empty, NplnTenant.Splatoon3));
        Assert.Equal("tenants/t-other", NplnNames.ResolveTenant("tenants/t-other", NplnTenant.Splatoon3));

        // Идентификатор извлекается только из ожидаемой коллекции.
        Assert.Equal("g", NplnSessionNames.IdIn(NplnNames.CurrentTenant + "/gameSessions/g", NplnSessionNames.GameSessions));
        Assert.Equal("u", NplnSessionNames.IdIn(tenant + "/gameSessions/g/userSessions/u", NplnSessionNames.UserSessions));
        Assert.Equal("g", NplnSessionNames.IdIn("g", NplnSessionNames.GameSessions));
        Assert.Null(NplnSessionNames.IdIn("tenants/current/users/current", NplnSessionNames.GameSessions));
        Assert.Null(NplnSessionNames.IdIn(string.Empty, NplnSessionNames.GameSessions));
        Assert.Equal(string.Empty, NplnSessionNames.UserOf("tenants/current/users/current"));
        Assert.Equal("u-abc", NplnSessionNames.UserOf(tenant + "/users/u-abc"));

        // Коллекция кодов комнаты пишется с большой буквы: SDK сравнивает её побайтно.
        Assert.Equal("GameSessionShortAliases", NplnSessionNames.ShortAliases);
        Assert.Equal("ABCDEF", NplnNames.LastSegment(NplnSessionNames.ShortAlias(tenant, "ABCDEF")));
        Assert.Equal(Guid.NewGuid().ToString().Length, NplnSessionNames.NewId().Length);
    }

    [Fact]
    public void PropertyMatch_TreatsEmptyAsAny_AndArrayAsMembership()
    {
        static Value Text(string text) => new() { StringValue = text };
        static Value Number(long value) => new() { IntegerValue = value };
        var have = new MapValue { Fields = { ["mode"] = Text("X"), ["region"] = Number(2) } };

        Assert.True(NplnPropertyMatch.Matches(have, null));
        Assert.True(NplnPropertyMatch.Matches(have, new MapValue()));
        Assert.True(NplnPropertyMatch.Matches(have, new MapValue { Fields = { ["mode"] = new Value { NullValue = Google.Protobuf.WellKnownTypes.NullValue.NullValue }, ["absent"] = new Value() } }));
        Assert.True(NplnPropertyMatch.Matches(have, new MapValue { Fields = { ["mode"] = Text("X"), ["region"] = Number(2) } }));
        Assert.False(NplnPropertyMatch.Matches(have, new MapValue { Fields = { ["mode"] = Text("Y") } }));
        Assert.False(NplnPropertyMatch.Matches(have, new MapValue { Fields = { ["missing"] = Text("X") } }));

        Assert.True(NplnPropertyMatch.Matches(have, new MapValue { Fields = { ["region"] = new Value { ArrayValue = new ArrayValue { Values = { Number(1), Number(2) } } } } }));
        Assert.False(NplnPropertyMatch.Matches(have, new MapValue { Fields = { ["region"] = new Value { ArrayValue = new ArrayValue { Values = { Number(1) } } } } }));
        Assert.False(NplnPropertyMatch.Matches(null, new MapValue { Fields = { ["mode"] = Text("X") } }));
    }

    [Fact]
    public void RefereeTeams_FollowTheMatchRule()
    {
        static NplnRoom Room(string config, int players)
        {
            var room = new NplnRoom(NplnTestServer.TenantResource, Guid.NewGuid().ToString("N"), null, config, DateTimeOffset.UnixEpoch);
            for (var rank = 1; rank <= players; rank++)
            {
                room.Connections["session-" + rank] = new NplnRoomConnection("session-" + rank, "u-" + rank, rank, DateTimeOffset.UnixEpoch);
            }

            return room;
        }

        static string[] Members(Value teams, string team) => teams.MapValue.Fields[team].ArrayValue.Values.Select(value => value.StringValue).ToArray();

        // Трёхцветная битва: 2 атакующих, 4 защищающих, 2 атакующих.
        var tricolor = NplnReferee.Teams(Room("fest_match_tricolor_oneshot_config", 8), new Dictionary<string, Value>());
        Assert.Equal(new[] { "u-1", "u-2" }, Members(tricolor, "team1"));
        Assert.Equal(new[] { "u-3", "u-4", "u-5", "u-6" }, Members(tricolor, "team2"));
        Assert.Equal(new[] { "u-7", "u-8" }, Members(tricolor, "team3"));

        // Обычная битва: по очереди team1 и team2 в порядке прихода.
        var regular = NplnReferee.Teams(Room("regular_match_config", 8), new Dictionary<string, Value>());
        Assert.Equal(new[] { "u-1", "u-3", "u-5", "u-7" }, Members(regular, "team1"));
        Assert.Equal(new[] { "u-2", "u-4", "u-6", "u-8" }, Members(regular, "team2"));
        Assert.Empty(Members(regular, "team3"));

        // Кооператив: вся команда в team1, о чём говорит и конфигурация, и поле запроса.
        var coop = NplnReferee.Teams(Room("coop_regular_config", 4), new Dictionary<string, Value> { ["coop_mode"] = new Value { StringValue = "BigRun" } });
        Assert.Equal(new[] { "u-1", "u-2", "u-3", "u-4" }, Members(coop, "team1"));
        Assert.Empty(Members(coop, "team2"));
        Assert.Empty(Members(coop, "team3"));
        var byContext = NplnReferee.Teams(Room("unknown_config", 3), new Dictionary<string, Value> { ["game_rule"] = new Value { StringValue = "FEST_TRICOLOR" } });
        Assert.Equal(new[] { "u-1", "u-2" }, Members(byContext, "team1"));
        Assert.Equal(new[] { "u-3" }, Members(byContext, "team2"));

        // Документ судьи распознаётся только по маркерам запроса и отчёта.
        Assert.Equal("100_room", NplnDocumentNames.VerdictId("p/docs/@@RefereeRequest/100_room"));
        Assert.Equal("100_room", NplnDocumentNames.VerdictId("p/docs/@@RefereeReport/100_room/User/session-1"));
        Assert.Null(NplnDocumentNames.VerdictId("p/docs/@@RefereeResult/100_room"));
        Assert.Equal("p/docs/@@RefereeResult/100_room", NplnDocumentNames.VerdictName("p/docs/@@RefereeReport/100_room/User/session-1", "100_room"));
        Assert.Equal("session-1", NplnDocumentNames.StationOwner("docs/__pgn/All/__pus/session-1"));
        Assert.Equal("session-1", NplnDocumentNames.ReportOwner("p/docs/@@RefereeReport/100_room/User/session-1"));
        Assert.Null(NplnDocumentNames.StationOwner("docs/__pgn/All/__stu/session-1"));
    }

    [Fact]
    public void TurnCredentials_FollowTheCoturnRestScheme()
    {
        const string secret = "coturn-static-auth-secret";
        var expires = new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);
        var (username, password) = NplnTurnCredentials.Issue(secret, "u-player", expires);

        Assert.Equal(expires.ToUnixTimeSeconds() + ":u-player", username);
        using var mac = new HMACSHA1(Encoding.UTF8.GetBytes(secret));
        Assert.Equal(mac.ComputeHash(Encoding.UTF8.GetBytes(username)), Convert.FromBase64String(password));
        Assert.NotEqual(NplnTurnCredentials.Issue("other", "u-player", expires).Password, password);
    }

    [Fact]
    public void SessionTokens_AreSignedByTheGroupKey_AndReadBackOnlyWhileLive()
    {
        using var key = new NplnSessionKey();
        var issuer = new NplnSessionTokenIssuer(key);
        var now = new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);
        var credential = NplnSessionCredential.Issue(now, TimeSpan.FromMinutes(10), "t-dce9377b-lp1", "room-1", "session-1", "u-player", "alpha", null, null);

        var token = issuer.Issue(credential);
        Assert.Equal(3, token.Split('.').Length);
        var read = issuer.ReadSession(token, now.AddMinutes(5));
        Assert.Equal("room-1", read?.GameSessionId);
        Assert.Equal("session-1", read?.UserSessionId);
        Assert.Equal("u-player", read?.UserName);
        Assert.Equal("gss", read?.Issuer);
        Assert.Null(issuer.ReadSession(token, now.AddMinutes(11)));
        Assert.Null(issuer.ReadSession(token + "x", now));
        Assert.Null(issuer.ReadSession(null, now));

        // Ключ другой: токен этого сервера не читается. Открытый ключ в JWK проверяет подпись.
        using var other = new NplnSessionKey();
        Assert.Null(new NplnSessionTokenIssuer(other).ReadSession(token, now));
        using var jwk = System.Text.Json.JsonDocument.Parse(key.PublicJwk);
        var parameters = new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint
            {
                X = Base64Url.DecodeFromChars(jwk.RootElement.GetProperty("x").GetString()!),
                Y = Base64Url.DecodeFromChars(jwk.RootElement.GetProperty("y").GetString()!),
            },
        };
        using var publicKey = ECDsa.Create(parameters);
        var parts = token.Split('.');
        Assert.True(publicKey.VerifyData(
            Encoding.ASCII.GetBytes(parts[0] + "." + parts[1]),
            Base64Url.DecodeFromChars(parts[2]),
            HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation));

        // Токен делегирования читается только тем, кому он выдан, и только пока жив.
        var delegation = issuer.Issue(NplnDelegationCredential.Issue(now, TimeSpan.FromMinutes(10), "u-mate", "u-host", "t-dce9377b-lp1", [DelegationAction.AnyParticipation]));
        var grant = issuer.ReadDelegation(delegation, now);
        Assert.Equal("u-mate", grant?.Delegator);
        Assert.Equal("u-host", grant?.Mandatary);
        Assert.Equal(DelegationAction.AnyParticipation, Assert.Single(grant!.Grants));
        Assert.Null(issuer.ReadDelegation(delegation, now.AddMinutes(11)));
        Assert.Null(issuer.ReadDelegation(token, now));

        // Атрибуты в токене лежат типизированными значениями.
        Assert.Equal("{\"role\":{\"type\":\"string\",\"value\":\"mate\"}}", NplnSessionCredential.AttributesJson(new MapValue { Fields = { ["role"] = new Value { StringValue = "mate" } } }));
        Assert.Equal("{\"latencies\":{}}", NplnSessionCredential.LatenciesJson(null));
    }
}
