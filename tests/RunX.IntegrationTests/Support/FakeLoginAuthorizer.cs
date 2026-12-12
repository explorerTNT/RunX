using System.Collections.Concurrent;
using RunX.Protocol.Ports;

namespace RunX.IntegrationTests.Support;

/// <summary>
/// Разрешение пользователя-заглушка: запоминает запросы и разрешает вход любого пользователя
/// тестовым PID и ключом, пока делегат не задаст иное.
/// </summary>
internal sealed class FakeLoginAuthorizer : ILoginAuthorizer
{
    private readonly ConcurrentQueue<(string Username, byte[] ExtraData)> _requests = new();

    /// <summary>Запросы, дошедшие до разрешения, в порядке поступления.</summary>
    public IReadOnlyList<(string Username, byte[] ExtraData)> Requests => _requests.ToArray();

    /// <summary>Разрешён ли вход. Без делегата разрешён.</summary>
    public Func<string, bool>? IsAllowed { get; set; }

    /// <inheritdoc />
    public ValueTask<LoginAuthorization> AuthorizeAsync(
        string username,
        ReadOnlyMemory<byte> extraData,
        CancellationToken cancellationToken)
    {
        _requests.Enqueue((username, extraData.ToArray()));
        var allowed = IsAllowed?.Invoke(username) ?? true;
        return new ValueTask<LoginAuthorization>(
            allowed
                ? LoginAuthorization.Allow(TicketTestSupport.UserPid, TicketTestSupport.SourceKey)
                : LoginAuthorization.Deny());
    }
}
