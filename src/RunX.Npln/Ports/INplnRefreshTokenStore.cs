using RunX.Npln.Domain;

namespace RunX.Npln.Ports;

/// <summary>Хранилище токенов обновления. Каждый токен расходуется один раз.</summary>
public interface INplnRefreshTokenStore
{
    /// <summary>Забирает сессию по токену и делает токен недействительным. null, если токен неизвестен.</summary>
    Task<NplnRefreshSession?> TakeAsync(string refreshToken, CancellationToken cancellationToken);

    Task SaveAsync(string refreshToken, NplnRefreshSession session, CancellationToken cancellationToken);
}
