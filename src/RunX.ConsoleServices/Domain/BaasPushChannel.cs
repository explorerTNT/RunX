namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Канал уведомлений консоли: связка пользователя консоли, аккаунта устройства и службы
/// push-уведомлений. Консоль регистрирует канал при привязке и ждёт в ответ полный
/// объект канала. Сам токен устройства RunX не использует: хранится, чтобы ответить
/// на чтение канала тем же объектом.
/// </summary>
/// <param name="UserId">Идентификатор пользователя консоли.</param>
/// <param name="DeviceAccountId">Идентификатор аккаунта устройства.</param>
/// <param name="Service">Имя службы уведомлений, например <c>npns</c>.</param>
/// <param name="DeviceToken">Токен устройства из запроса консоли.</param>
/// <param name="CreatedAt">Время создания в UTC.</param>
/// <param name="UpdatedAt">Время изменения в UTC.</param>
public sealed record BaasPushChannel(
    string UserId,
    string DeviceAccountId,
    string Service,
    string DeviceToken,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    /// <summary>Возвращает канал с новым токеном и временем изменения.</summary>
    public BaasPushChannel WithToken(string service, string deviceToken, DateTimeOffset now) =>
        new(UserId, DeviceAccountId, service, deviceToken, CreatedAt, now);

    /// <summary>Не выводит токен устройства.</summary>
    public override string ToString() => $"BaasPushChannel {{ Service = {Service}, UpdatedAt = {UpdatedAt:O} }}";

    /// <summary>Собирает полный объект канала для ответа консоли.</summary>
    public IReadOnlyDictionary<string, object> ToDocument() =>
        new Dictionary<string, object>
        {
            ["createdAt"] = CreatedAt.ToUnixTimeMilliseconds(),
            ["deviceAccountId"] = DeviceAccountId,
            ["deviceAttributes"] = new Dictionary<string, object>(),
            ["deviceToken"] = DeviceToken,
            ["service"] = Service,
            ["updatedAt"] = UpdatedAt.ToUnixTimeMilliseconds(),
            ["userAttributes"] = new Dictionary<string, object>(),
            ["userId"] = UserId,
        };
}
