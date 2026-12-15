using System.Buffers.Text;
using RunX.ConsoleServices.Ports;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Сценарий вызова dauth: выдаёт вызов на одну минуту и проверяет вызов, присланный
/// в запросе токена. Кодировка значения приводится к канонической (base64url без дополнения),
/// поэтому консоль может прислать вызов и с дополнением.
/// </summary>
public sealed class DauthChallengeService
{
    /// <summary>Наибольшая длина значения вызова, которое вообще рассматривается.</summary>
    public const int MaxEncodedLength = 128;

    private readonly IDauthChallengeStore _store;
    private readonly IConsoleRandom _random;
    private readonly TimeProvider _clock;

    /// <summary>Создаёт сценарий вызова.</summary>
    public DauthChallengeService(IDauthChallengeStore store, IConsoleRandom random, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(clock);
        _store = store;
        _random = random;
        _clock = clock;
    }

    /// <summary>Выдаёт новый вызов и сохраняет его сроком на одну минуту.</summary>
    public async Task<DauthChallenge> CreateAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Два отдельных запроса генератору: у вызова и у данных разные размеры.
        var challenge = new DauthChallenge(
            _random.NextBytes(DauthChallenge.ChallengeSize),
            _random.NextBytes(DauthChallenge.DataSize),
            _clock.GetUtcNow() + DauthChallenge.Lifetime);
        await _store.SaveAsync(challenge, cancellationToken);
        return challenge;
    }

    /// <summary>Проверяет вызов из запроса токена.</summary>
    public async Task<DauthChallengeCheck> CheckAsync(string? encodedChallenge, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!TryCanonicalize(encodedChallenge, out var canonical))
        {
            return DauthChallengeCheck.Malformed;
        }

        var stored = await _store.FindAsync(canonical, cancellationToken);
        if (stored is null)
        {
            return DauthChallengeCheck.Unknown;
        }

        return stored.IsExpiredAt(_clock.GetUtcNow()) ? DauthChallengeCheck.Expired : DauthChallengeCheck.Valid;
    }

    // Ключ хранилища: каноническая запись base64url без дополнения.
    private static bool TryCanonicalize(string? encodedChallenge, out string canonical)
    {
        canonical = string.Empty;
        if (encodedChallenge is null || encodedChallenge.Length is 0 or > MaxEncodedLength)
        {
            return false;
        }

        try
        {
            var decoded = Base64Url.DecodeFromChars(encodedChallenge);
            if (decoded.Length == 0)
            {
                return false;
            }

            canonical = Base64Url.EncodeToString(decoded);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
