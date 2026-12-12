using System.Collections.Concurrent;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests.TestDoubles;

/// <summary>
/// Разрешение пользователя-заглушка: запоминает запросы и отвечает так, как задано делегатом.
/// Без делегата разрешает вход любого пользователя с тестовым PID и ключом.
/// </summary>
internal sealed class FakeLoginAuthorizer(ulong pid = TicketTestData.UserPid, byte[]? sourceKey = null) : ILoginAuthorizer
{
    private readonly byte[] _sourceKey = sourceKey ?? TicketTestData.SourceKey;

    private readonly ConcurrentQueue<(string Username, byte[] ExtraData)> _requests = new();

    /// <summary>Запросы, дошедшие до разрешения, в порядке поступления.</summary>
    public IReadOnlyList<(string Username, byte[] ExtraData)> Requests => _requests.ToArray();

    /// <summary>Поведение: делегат возвращает решение или бросает исключение.</summary>
    public Func<string, ReadOnlyMemory<byte>, CancellationToken, ValueTask<LoginAuthorization>>? Behavior { get; set; }

    /// <inheritdoc />
    public ValueTask<LoginAuthorization> AuthorizeAsync(
        string username,
        ReadOnlyMemory<byte> extraData,
        CancellationToken cancellationToken)
    {
        _requests.Enqueue((username, extraData.ToArray()));
        return Behavior?.Invoke(username, extraData, cancellationToken)
            ?? new ValueTask<LoginAuthorization>(LoginAuthorization.Allow(pid, _sourceKey));
    }
}
