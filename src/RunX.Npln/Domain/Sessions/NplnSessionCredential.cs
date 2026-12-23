using System.Text.Json;
using System.Text.Json.Serialization;
using Google.Protobuf;
using Nn.Npln.Common;
using Nn.Npln.Matchmaking.V1;

namespace RunX.Npln.Domain.Sessions;

/// <summary>
/// Заявки токена сессии (издатель gss), который игра получает в MatchedUserSession и которым
/// подключается к службе сессий. Состав заявок снят с настоящего ответа: слой Pia разбирает его сам.
/// </summary>
public sealed record NplnSessionCredential(
    [property: JsonPropertyName("exp")] long ExpiresAtUnixSeconds,
    [property: JsonPropertyName("iat")] long IssuedAtUnixSeconds,
    [property: JsonPropertyName("iss")] string Issuer,
    [property: JsonPropertyName("sub")] string UserName,
    [property: JsonPropertyName("gamesync")] NplnGamesyncClaims Session)
{
    public const string IssuerName = "gss";

    public string GameSessionId => Session.GameSessionId;

    public string UserSessionId => Session.UserSessionId;

    public static NplnSessionCredential Issue(
        DateTimeOffset now,
        TimeSpan lifetime,
        string tenantId,
        string gameSessionId,
        string userSessionId,
        string userName,
        string team,
        MapValue? attributes,
        LatencyData? latencies) => new(
        now.Add(lifetime).ToUnixTimeSeconds(),
        now.ToUnixTimeSeconds(),
        IssuerName,
        userName,
        new NplnGamesyncClaims
        {
            Attributes = AttributesJson(attributes),
            GameSessionId = gameSessionId,
            Latencies = LatenciesJson(latencies),
            Team = team,
            TenantId = tenantId,
            Kind = 1,
            UserName = userName,
            UserSessionId = userSessionId,
        });

    public bool IsLiveAt(DateTimeOffset now) => ExpiresAtUnixSeconds > now.ToUnixTimeSeconds();

    public string ToJson() => JsonSerializer.Serialize(this);

    /// <summary>Разбирает заявки. null, если текст не заявки токена сессии.</summary>
    public static NplnSessionCredential? FromJson(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<NplnSessionCredential>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Атрибуты в виде типизированных значений, как в настоящем токене.</summary>
    public static string AttributesJson(MapValue? attributes)
    {
        var typed = new SortedDictionary<string, object>(StringComparer.Ordinal);
        if (attributes is not null)
        {
            foreach (var (key, value) in attributes.Fields)
            {
                var (kind, scalar) = value.ValueTypeCase switch
                {
                    Value.ValueTypeOneofCase.StringValue => ("string", (object)value.StringValue),
                    Value.ValueTypeOneofCase.IntegerValue => ("integer", (object)value.IntegerValue),
                    Value.ValueTypeOneofCase.DoubleValue => ("double", (object)value.DoubleValue),
                    Value.ValueTypeOneofCase.BooleanValue => ("boolean", (object)value.BooleanValue),
                    _ => (string.Empty, (object)string.Empty),
                };
                if (kind.Length > 0)
                {
                    typed[key] = new { type = kind, value = scalar };
                }
            }
        }

        return JsonSerializer.Serialize(typed);
    }

    /// <summary>Задержки до регионов в наносекундах.</summary>
    public static string LatenciesJson(LatencyData? latencies)
    {
        var regions = new SortedDictionary<string, object>(StringComparer.Ordinal);
        if (latencies is not null)
        {
            foreach (var (region, latency) in latencies.Latencies)
            {
                regions[region] = new { nanos = latency.Seconds * 1_000_000_000L + latency.Nanos };
            }
        }

        return JsonSerializer.Serialize(new { latencies = regions });
    }
}
