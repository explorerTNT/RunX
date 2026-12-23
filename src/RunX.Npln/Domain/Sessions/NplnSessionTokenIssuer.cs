using RunX.Npln.Ports;
using RunX.Npln.Ports.Sessions;

namespace RunX.Npln.Domain.Sessions;

/// <summary>
/// Выпуск и проверка токенов группы сессий: токена сессии (matchmaking id token и опознание
/// в службе сессий) и токена делегирования. Оба подписаны ключом группы через порт каркаса,
/// и проверяется подпись и срок: токен этого сервера годен только до истечения.
/// </summary>
public sealed class NplnSessionTokenIssuer(INplnSessionSigner signer)
{
    public string Issue(NplnSessionCredential credential) => NplnJws.Sign(signer, signer.Kid, credential.ToJson());

    public string Issue(NplnDelegationCredential credential) => NplnJws.Sign(signer, signer.Kid, credential.ToJson());

    /// <summary>Токен сессии, подписанный этим сервером и не просроченный. Иначе null.</summary>
    public NplnSessionCredential? ReadSession(string? token, DateTimeOffset now)
    {
        var credential = NplnJws.Read(signer, token) is { } json ? NplnSessionCredential.FromJson(json) : null;
        return credential is { Issuer: NplnSessionCredential.IssuerName } live
            && live.IsLiveAt(now)
            && live.GameSessionId.Length > 0
            ? live
            : null;
    }

    /// <summary>Токен делегирования, подписанный этим сервером и не просроченный. Иначе null.</summary>
    public NplnDelegationCredential? ReadDelegation(string? token, DateTimeOffset now)
    {
        var credential = NplnJws.Read(signer, token) is { } json ? NplnDelegationCredential.FromJson(json) : null;
        return credential is { Issuer: NplnDelegationCredential.IssuerName } live
            && live.IsLiveAt(now)
            && live.Delegator.Length > 0
            && live.Mandatary.Length > 0
            ? live
            : null;
    }
}
