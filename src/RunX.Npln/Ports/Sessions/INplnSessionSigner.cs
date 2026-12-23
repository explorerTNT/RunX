namespace RunX.Npln.Ports.Sessions;

/// <summary>Ключ подписи токенов группы сессий: порт каркаса плюс то, чего ему не хватает для IssuePublicKey.</summary>
public interface INplnSessionSigner : INplnTokenSigner
{
    /// <summary>Идентификатор ключа в заголовке токена.</summary>
    string Kid { get; }

    /// <summary>Открытый ключ проверки в виде JWK (EC, P-256).</summary>
    string PublicJwk { get; }
}
