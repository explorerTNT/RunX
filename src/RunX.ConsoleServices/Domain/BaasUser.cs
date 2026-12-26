using System.Globalization;
using System.Text.Json;
using RunX.Identity.Domain;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Пользователь консоли в BaaS. До привязки к аккаунту RunX это временный пользователь,
/// созданный для аккаунта устройства; после привязки пользователь получает постоянный
/// идентификатор, выведенный из аккаунта RunX, и связь с ним. Поля, которые консоль
/// изменяет сама (ник, страна, дата рождения, сведения об аккаунте консоли и другие),
/// хранятся в <see cref="Attributes"/> по путям вида <c>extras/self/nxAccount</c>.
/// </summary>
/// <remarks>
/// В атрибутах может лежать blob профиля консоли, поэтому <see cref="ToString"/>
/// не выводит ни атрибутов, ни идентификаторов.
/// </remarks>
public sealed record BaasUser
{
    /// <summary>
    /// Минимальный промежуток между обновлениями отметки последнего обращения: пока она свежая,
    /// <see cref="Touch"/> возвращает ту же запись и хранилище не пишется.
    /// </summary>
    public static readonly TimeSpan LastSeenInterval = TimeSpan.FromSeconds(30);

    /// <summary>Создаёт пользователя.</summary>
    /// <param name="id">Идентификатор: 16 шестнадцатеричных цифр.</param>
    /// <param name="accountId">Аккаунт RunX или null, пока пользователь не привязан.</param>
    /// <param name="nintendoAccountId">Идентификатор аккаунта для консоли (NaID) или null.</param>
    /// <param name="friendCode">Код друга или null.</param>
    /// <param name="linkedAt">Время привязки или время создания.</param>
    /// <param name="deviceAccountIds">Аккаунты устройства, отнесённые к пользователю.</param>
    /// <param name="attributes">Поля, заданные консолью: путь в JSON без ведущей косой черты.</param>
    /// <param name="createdAt">Время создания в UTC.</param>
    /// <param name="updatedAt">Время изменения в UTC.</param>
    /// <param name="lastSeenAt">Время последнего успешного входа или запроса консоли или null, если отметки нет.</param>
    public BaasUser(
        string id,
        AccountId? accountId,
        string? nintendoAccountId,
        string? friendCode,
        DateTimeOffset linkedAt,
        IReadOnlyList<string> deviceAccountIds,
        IReadOnlyDictionary<string, JsonElement> attributes,
        DateTimeOffset createdAt,
        DateTimeOffset updatedAt,
        DateTimeOffset? lastSeenAt = null)
    {
        if (!ConsoleAccountIds.IsConsoleId(id))
        {
            throw new ArgumentException("Идентификатор пользователя состоит из 16 шестнадцатеричных цифр.", nameof(id));
        }

        ArgumentNullException.ThrowIfNull(deviceAccountIds);
        ArgumentNullException.ThrowIfNull(attributes);

        Id = id;
        AccountId = accountId;
        NintendoAccountId = nintendoAccountId;
        FriendCode = friendCode;
        LinkedAt = linkedAt;
        DeviceAccountIds = deviceAccountIds;
        Attributes = attributes;
        CreatedAt = createdAt;
        UpdatedAt = updatedAt;
        LastSeenAt = lastSeenAt;
    }

    /// <summary>Идентификатор пользователя: 16 шестнадцатеричных цифр.</summary>
    public string Id { get; }

    /// <summary>Аккаунт RunX или null, пока пользователь не привязан.</summary>
    public AccountId? AccountId { get; }

    /// <summary>true, если пользователь привязан к аккаунту RunX.</summary>
    public bool IsLinked => AccountId is not null;

    /// <summary>Идентификатор аккаунта для консоли (NaID) или null.</summary>
    public string? NintendoAccountId { get; }

    /// <summary>Код друга или null.</summary>
    public string? FriendCode { get; }

    /// <summary>Время привязки или время создания.</summary>
    public DateTimeOffset LinkedAt { get; }

    /// <summary>Аккаунты устройства, отнесённые к пользователю.</summary>
    public IReadOnlyList<string> DeviceAccountIds { get; }

    /// <summary>Поля, заданные консолью: путь в JSON без ведущей косой черты.</summary>
    public IReadOnlyDictionary<string, JsonElement> Attributes { get; }

    /// <summary>Время создания в UTC.</summary>
    public DateTimeOffset CreatedAt { get; }

    /// <summary>Время изменения в UTC.</summary>
    public DateTimeOffset UpdatedAt { get; }

    /// <summary>
    /// Время последнего успешного входа или запроса консоли в UTC: единственная отметка присутствия,
    /// других сведений о том, что консоль в сети, RunX не собирает. Отдельно от <see cref="UpdatedAt"/>,
    /// потому что время изменения участвует в заголовках кеширования.
    /// </summary>
    public DateTimeOffset? LastSeenAt { get; }

    /// <summary>Метка версии для заголовков кеширования: меняется вместе со временем изменения.</summary>
    public string ETag => "\"" + UpdatedAt.ToUnixTimeMilliseconds().ToString("x16", CultureInfo.InvariantCulture) + "\"";

    /// <summary>Создаёт временного пользователя для новой консоли без аккаунта RunX.</summary>
    public static BaasUser CreateDevice(string id, DateTimeOffset now) =>
        new(id, null, null, null, now, [], new Dictionary<string, JsonElement>(StringComparer.Ordinal), now, now, now);

    /// <summary>Создаёт пользователя, привязанный к аккаунту RunX.</summary>
    public static BaasUser CreateLinked(
        string id,
        AccountId accountId,
        string nintendoAccountId,
        string friendCode,
        DateTimeOffset now) =>
        new(
            id,
            accountId,
            nintendoAccountId,
            friendCode,
            now,
            [],
            new Dictionary<string, JsonElement>(StringComparer.Ordinal),
            now,
            now,
            now);

    /// <summary>Возвращает значение поля по пути или null, если поле не задано.</summary>
    public JsonElement? Attribute(string path) =>
        Attributes.TryGetValue(path, out var value) ? value : null;

    /// <summary>Возвращает строковое поле по пути или null, если оно не задано или не строка.</summary>
    public string? AttributeString(string path) =>
        Attribute(path) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;

    /// <summary>Возвращает строковое поле по пути или <paramref name="fallback"/>, если оно не задано.</summary>
    public string AttributeString(string path, string fallback) => AttributeString(path) ?? fallback;

    /// <summary>Возвращает логическое поле по пути или <paramref name="fallback"/>.</summary>
    public bool AttributeBool(string path, bool fallback) =>
        Attribute(path) is { ValueKind: JsonValueKind.True or JsonValueKind.False } value ? value.GetBoolean() : fallback;

    /// <summary>Возвращает числовое поле по пути или <paramref name="fallback"/>.</summary>
    public long AttributeNumber(string path, long fallback) =>
        Attribute(path) is { ValueKind: JsonValueKind.Number } value && value.TryGetInt64(out var number) ? number : fallback;

    /// <summary>
    /// Отмечает успешный вход или запрос консоли. Пока отметка свежее <see cref="LastSeenInterval"/>,
    /// возвращается та же запись: хранилище пишется не чаще раза в промежуток. Время не движется назад.
    /// </summary>
    public BaasUser Touch(DateTimeOffset now) =>
        LastSeenAt is { } last && now - last < LastSeenInterval
            ? this
            : new BaasUser(Id, AccountId, NintendoAccountId, FriendCode, LinkedAt, DeviceAccountIds, Attributes, CreatedAt, UpdatedAt, now);

    /// <summary>Возвращает пользователя с другими полями, заданными консолью.</summary>
    public BaasUser WithAttributes(IReadOnlyDictionary<string, JsonElement> attributes, DateTimeOffset now) =>
        new(Id, AccountId, NintendoAccountId, FriendCode, LinkedAt, DeviceAccountIds, attributes, CreatedAt, now, now);

    /// <summary>Возвращает пользователя с дополнительным аккаунтом устройства.</summary>
    public BaasUser WithDeviceAccount(string deviceAccountId, DateTimeOffset now) =>
        DeviceAccountIds.Contains(deviceAccountId, StringComparer.Ordinal)
            ? this
            : new BaasUser(
                Id,
                AccountId,
                NintendoAccountId,
                FriendCode,
                LinkedAt,
                [.. DeviceAccountIds, deviceAccountId],
                Attributes,
                CreatedAt,
                now,
                now);

    /// <summary>Возвращает пользователя без аккаунта устройства.</summary>
    public BaasUser WithoutDeviceAccount(string deviceAccountId, DateTimeOffset now)
    {
        var remaining = DeviceAccountIds.Where(id => !string.Equals(id, deviceAccountId, StringComparison.Ordinal)).ToList();
        return remaining.Count == DeviceAccountIds.Count
            ? this
            : new BaasUser(Id, AccountId, NintendoAccountId, FriendCode, LinkedAt, remaining, Attributes, CreatedAt, now, now);
    }

    /// <summary>Не выводит идентификаторы и поля консоли.</summary>
    public override string ToString() =>
        $"BaasUser {{ Linked = {IsLinked}, DeviceAccounts = {DeviceAccountIds.Count}, UpdatedAt = {UpdatedAt:O}, LastSeenAt = {LastSeenAt:O} }}";
}
