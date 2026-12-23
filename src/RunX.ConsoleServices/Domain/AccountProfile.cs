namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Профиль аккаунта на сервере аккаунтов (<c>GET /2.0.0/users/me</c>). Поля перечислены
/// явно, как у настоящего ответа. Почты у аккаунта RunX нет, поэтому флаги почты выключены;
/// согласия с условиями приняты, иначе консоль требует принять их заново. Флаг членства
/// повторяет ответ сервера проверки членства (<c>ConsoleServices:MembershipActive</c>).
/// </summary>
public static class AccountProfile
{
    /// <summary>Запись согласия на рассылку: не согласен, время изменения не задано.</summary>
    private static readonly IReadOnlyDictionary<string, object> EmailOptOut = new Dictionary<string, object>
    {
        ["optedIn"] = false,
        ["updatedAt"] = 0,
    };

    /// <summary>Запись разрешения аналитики: не разрешено, время изменения не задано.</summary>
    private static readonly IReadOnlyDictionary<string, object> AnalyticsPermission = new Dictionary<string, object>
    {
        ["updatedAt"] = 0,
        ["permitted"] = false,
    };

    /// <summary>Собирает профиль.</summary>
    /// <param name="nintendoAccountId">Идентификатор аккаунта для консоли (NaID): поле <c>id</c>.</param>
    /// <param name="nickname">Ник аккаунта RunX.</param>
    /// <param name="membershipActive">true, если аккаунт считается с действующей подпиской.</param>
    public static IReadOnlyDictionary<string, object?> From(string nintendoAccountId, string nickname, bool membershipActive)
    {
        ArgumentException.ThrowIfNullOrEmpty(nintendoAccountId);
        ArgumentNullException.ThrowIfNull(nickname);
        return new Dictionary<string, object?>
        {
            ["id"] = nintendoAccountId,
            ["nickname"] = nickname,
            ["screenName"] = nickname,
            ["loginId"] = null,
            ["email"] = string.Empty,
            ["emailVerified"] = false,
            ["emailOptedIn"] = false,
            ["emailOptedInUpdatedAt"] = 0,
            ["eachEmailOptedIn"] = new Dictionary<string, object>
            {
                ["survey"] = EmailOptOut,
                ["deals"] = EmailOptOut,
            },
            ["agreedTerms"] = new Dictionary<string, object> { ["EULA"] = true, ["privacyPolicy"] = true },
            ["termsAgreementRequired"] = false,
            ["phoneNumberEnabled"] = false,
            ["summary"] = new Dictionary<string, object>
            {
                ["nintendo"] = new Dictionary<string, object> { ["hasMembership"] = membershipActive },
            },
            ["birthday"] = ConsoleProfile.Birthday,
            ["gender"] = ConsoleProfile.Gender,
            ["country"] = ConsoleProfile.Country,
            ["language"] = ConsoleProfile.Language,
            ["region"] = null,
            ["timezone"] = new Dictionary<string, object>
            {
                ["id"] = ConsoleProfile.TimezoneId,
                ["name"] = ConsoleProfile.TimezoneName,
                ["utcOffset"] = ConsoleProfile.TimezoneOffset,
                ["utcOffsetSeconds"] = ConsoleProfile.TimezoneOffsetSeconds,
            },
            ["analyticsOptedIn"] = false,
            ["analyticsOptedInUpdatedAt"] = 0,
            ["analyticsPermissions"] = new Dictionary<string, object>
            {
                ["internalAnalysis"] = AnalyticsPermission,
                ["targetMarketing"] = AnalyticsPermission,
            },
            ["clientFriendsOptedIn"] = true,
            ["clientFriendsOptedInUpdatedAt"] = 0,
            ["isChild"] = false,
            ["iconUri"] = string.Empty,
            ["links"] = new Dictionary<string, object>(),
            ["createdAt"] = 0,
            ["updatedAt"] = 0,
        };
    }
}
