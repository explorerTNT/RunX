namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Результат входа или привязки: объект пользователя и токены либо статус отказа.
/// Значения токенов в журнал не попадают.
/// </summary>
/// <param name="Status">Статус: успех или причина отказа.</param>
/// <param name="User">Объект пользователя или null при отказе.</param>
/// <param name="AccessToken">Токен пользователя или null при отказе.</param>
/// <param name="IdToken">Идентификатор пользователя или null при отказе.</param>
public sealed record BaasLoginResult(BaasLoginStatus Status, IReadOnlyDictionary<string, object>? User, IssuedToken? AccessToken, IssuedToken? IdToken)
{
    /// <summary>true, если вход выполнен.</summary>
    public bool IsSuccess => Status == BaasLoginStatus.Ok;

    /// <summary>Создаёт успешный результат.</summary>
    public static BaasLoginResult Success(IReadOnlyDictionary<string, object> user, IssuedToken accessToken, IssuedToken idToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(accessToken);
        ArgumentNullException.ThrowIfNull(idToken);
        return new BaasLoginResult(BaasLoginStatus.Ok, user, accessToken, idToken);
    }

    /// <summary>Создаёт отказ со статусом.</summary>
    public static BaasLoginResult Failure(BaasLoginStatus status) =>
        status == BaasLoginStatus.Ok
            ? throw new ArgumentException("Отказ не может иметь статус успеха.", nameof(status))
            : new BaasLoginResult(status, null, null, null);
}
