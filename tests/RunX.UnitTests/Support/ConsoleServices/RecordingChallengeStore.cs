using RunX.ConsoleServices.Domain;
using RunX.ConsoleServices.Ports;

namespace RunX.UnitTests.Support.ConsoleServices;

/// <summary>
/// Хранилище вызовов для проверок домена: хранит всё, что сохранено, ничего не удаляет
/// и не следит за сроком. Так проверяется собственная проверка срока в домене.
/// </summary>
internal sealed class RecordingChallengeStore : IDauthChallengeStore
{
    private readonly Dictionary<string, DauthChallenge> _challenges = new(StringComparer.Ordinal);

    /// <summary>Все сохранённые вызовы.</summary>
    public IReadOnlyCollection<DauthChallenge> Challenges => _challenges.Values;

    /// <inheritdoc />
    public Task SaveAsync(DauthChallenge challenge, CancellationToken cancellationToken)
    {
        _challenges[challenge.Encoded] = challenge;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<DauthChallenge?> FindAsync(string encodedChallenge, CancellationToken cancellationToken) =>
        Task.FromResult(_challenges.GetValueOrDefault(encodedChallenge));
}
