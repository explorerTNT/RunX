using Grpc.Core;

namespace RunX.NplnTests.Sessions;

/// <summary>Игрок теста: токен доступа NPLN и его имя в тенанте.</summary>
public sealed record SessionTestPlayer(string AccessToken, string UserName)
{
    /// <summary>Метаданные вызова, как у игры: тенант, токен и имя игрока.</summary>
    public Metadata Caller => NplnTestServer.CallerMetadata(AccessToken, UserName);
}
