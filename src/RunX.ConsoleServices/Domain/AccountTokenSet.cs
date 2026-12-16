namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Набор токенов сервера аккаунтов для ответа на обмен. Токены обновления и сессии
/// возвращаются теми же строками, что хранит консоль: они самодостаточные, и сервер
/// ничего не должен помнить о них.
/// </summary>
/// <param name="Subject">Аккаунт, для которого выданы токены.</param>
/// <param name="AccessToken">Токен доступа.</param>
/// <param name="IdToken">Идентификатор аккаунта.</param>
/// <param name="RefreshToken">Токен обновления.</param>
/// <param name="SessionToken">Токен сессии.</param>
/// <param name="Scope">Права из запроса или кода авторизации.</param>
public sealed record AccountTokenSet(
    AccountTokenSubject Subject,
    IssuedToken AccessToken,
    IssuedToken IdToken,
    string RefreshToken,
    string SessionToken,
    string Scope);
