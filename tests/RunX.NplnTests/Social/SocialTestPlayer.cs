using Grpc.Core;

namespace RunX.NplnTests.Social;

/// <summary>Игрок, вошедший в тенант тестового сервера.</summary>
public sealed record SocialTestPlayer(string AccessToken, string UserName)
{
    /// <summary>Метаданные вызова этого игрока: тенант, токен и uid.</summary>
    public Metadata Metadata => NplnTestServer.CallerMetadata(AccessToken, UserName);

    /// <summary>Имя ресурса игрока с настоящим тенантом.</summary>
    public string Resource => NplnTestServer.TenantResource + "/users/" + UserName;
}
