using RunX.Identity.Domain;

namespace RunX.Identity.Ports;

/// <summary>
/// Порт свёртки токена доступа в хеш для хранения и поиска. Сам токен в хранилище
/// не попадает.
/// </summary>
public interface ITokenHasher
{
    /// <summary>Возвращает хеш токена в виде, пригодном для хранения: одинаковому токену соответствует тот же хеш.</summary>
    ValueTask<string> HashAsync(AccessToken token, CancellationToken cancellationToken);
}
