using System.Globalization;
using RunX.ConsoleServices.Ports;
using RunX.Identity.Domain;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Идентификаторы аккаунта RunX для консоли. Консоль ожидает идентификаторы в форме
/// настоящих (16 шестнадцатеричных цифр), поэтому они выводятся из внутреннего
/// <see cref="AccountId"/> детерминированно: первые 8 байт SHA-256 от идентификатора
/// с префиксом назначения. Соответствие не нужно хранить, а восстановить внутренний
/// идентификатор из них нельзя.
/// </summary>
public static class ConsoleAccountIds
{
    /// <summary>Длина идентификатора в символах: 8 байт в шестнадцатеричной записи.</summary>
    public const int Length = 16;

    /// <summary>Число цифр в коде друга.</summary>
    public const int FriendCodeDigits = 12;

    private const string NintendoAccountPrefix = "runx:na:";
    private const string BaasPrefix = "runx:baas:";
    private const string FriendCodePrefix = "runx:friend:";
    private const string HexFormat = "x16";

    /// <summary>Идентификатор аккаунта для сервера аккаунтов (NaID): <c>sub</c> токенов Accounts.</summary>
    public static string NintendoAccountId(AccountId accountId, IConsoleDigest digest) =>
        Hex(digest, NintendoAccountPrefix, accountId);

    /// <summary>Идентификатор пользователя для сервера аккаунтов консоли (BaasID).</summary>
    public static string BaasUserId(AccountId accountId, IConsoleDigest digest) => Hex(digest, BaasPrefix, accountId);

    /// <summary>Код друга: 12 цифр с ведущими нулями.</summary>
    public static string FriendCode(AccountId accountId, IConsoleDigest digest)
    {
        ArgumentNullException.ThrowIfNull(digest);
        var bytes = digest.Sha256(System.Text.Encoding.UTF8.GetBytes(FriendCodePrefix + accountId.Value.ToString(HexFormat, CultureInfo.InvariantCulture)));
        var number = System.Buffers.Binary.BinaryPrimitives.ReadUInt64LittleEndian(bytes) % 1_000_000_000_000UL;
        return number.ToString("D12", CultureInfo.InvariantCulture);
    }

    /// <summary>true, если строка выглядит как идентификатор консоли: 16 шестнадцатеричных цифр.</summary>
    public static bool IsConsoleId(string? value) =>
        value is { Length: Length } && value.All(Uri.IsHexDigit);

    private static string Hex(IConsoleDigest digest, string prefix, AccountId accountId)
    {
        ArgumentNullException.ThrowIfNull(digest);
        if (accountId.IsNone)
        {
            throw new ArgumentException("Идентификатор аккаунта не задан.", nameof(accountId));
        }

        var bytes = digest.Sha256(
            System.Text.Encoding.UTF8.GetBytes(prefix + accountId.Value.ToString(HexFormat, CultureInfo.InvariantCulture)));
        return Convert.ToHexStringLower(bytes.AsSpan(0, Length / 2));
    }
}
