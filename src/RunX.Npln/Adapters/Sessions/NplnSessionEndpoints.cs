
namespace RunX.Npln.Adapters.Sessions;

/// <summary>
/// Адреса, которые группа сессий отдаёт игре, после подстановки значений по умолчанию.
/// Сервер отдаёт только адреса своего сервера RunX и ничего не выдумывает: без PublicHost
/// и без явных адресов STUN ответ будет явной ошибкой, а не пустым набором.
/// </summary>
public sealed record NplnSessionEndpoints(
    string SessionHost,
    int SessionPort,
    string? LatencyHost,
    int LatencyPort,
    string? StunHost,
    int StunPort,
    string? TurnHost,
    int TurnPort,
    string TurnSecret)
{
    public bool HasStun => !string.IsNullOrWhiteSpace(StunHost);

    /// <summary>TURN выдаётся только вместе с секретом: без него учётные данные невозможны, и остаётся один STUN.</summary>
    public bool HasTurn => !string.IsNullOrWhiteSpace(TurnHost) && TurnSecret.Length > 0;

    public static NplnSessionEndpoints Resolve(NplnSessionsOptions sessions, NplnOptions npln)
    {
        var publicHost = npln.PublicHost.Trim();
        var stunHost = First(sessions.StunHost, publicHost);
        var latencyHost = First(sessions.LatencyHost, stunHost);
        var turnHost = First(sessions.TurnHost, sessions.TurnSecret.Length > 0 ? publicHost : null);
        return new NplnSessionEndpoints(
            publicHost,
            npln.PublicSessionPort,
            latencyHost,
            sessions.LatencyPort > 0 ? sessions.LatencyPort : sessions.StunPort,
            stunHost,
            sessions.StunPort,
            turnHost,
            sessions.TurnPort,
            sessions.TurnSecret);
    }

    private static string? First(params string?[] candidates) => candidates.FirstOrDefault(candidate => !string.IsNullOrWhiteSpace(candidate));
}
