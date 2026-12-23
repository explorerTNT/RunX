namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Состояние подписки аккаунта RunX для проверки членства на сервере
/// <c>capi.lp1.op2.nintendo.net</c>. Подписка в RunX не продаётся: настройкой
/// <c>ConsoleServices:MembershipActive</c> каждый аккаунт считается действительным членом,
/// иначе консоль не открывает онлайн-функции за отсутствием подписки.
/// </summary>
/// <remarks>
/// Состав полей настоящего ответа в открытых описаниях не приведён (там есть только пути).
/// Объект собирается по нескольким предполагаемым формам сразу: общее состояние, объект
/// подписки и список записей. Какую из них разбирает консоль, выясняется на устройстве.
/// </remarks>
public static class Membership
{
    /// <summary>На сколько дней вперёд действует подписка.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(10 * 365);

    /// <summary>Собирает ответ о действующей подписке.</summary>
    /// <param name="now">Текущее время в UTC.</param>
    public static IReadOnlyDictionary<string, object> Active(DateTimeOffset now)
    {
        var expiresAt = now.Add(Lifetime).ToUnixTimeSeconds();
        return new Dictionary<string, object>
        {
            ["active"] = true,
            ["membership"] = Entry(expiresAt),
            ["items"] = new List<object> { Entry(expiresAt) },
        };
    }

    private static Dictionary<string, object> Entry(long expiresAt) =>
        new() { ["active"] = true, ["expires_at"] = expiresAt };
}
