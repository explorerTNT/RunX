using Grpc.Core;

namespace RunX.NplnTests.Social;

/// <summary>Читает серверный поток с пределом времени: игрок не ждёт ответ вечно.</summary>
internal sealed class SocialStreamReader<T>(IAsyncStreamReader<T> reader) where T : class
{
    private Task<bool>? _reading;

    /// <summary>Следующее сообщение. TimeoutException: за срок ничего не пришло.</summary>
    public async Task<T> NextAsync(TimeSpan timeout)
    {
        _reading ??= reader.MoveNext(CancellationToken.None);
        bool arrived;
        try
        {
            arrived = await _reading.WaitAsync(timeout);
        }
        catch (TimeoutException)
        {
            throw new TimeoutException("нет сообщения за " + timeout);
        }

        _reading = null;
        if (!arrived)
        {
            throw new InvalidOperationException("поток закрылся сам");
        }

        return reader.Current;
    }

    /// <summary>Следующее сообщение за срок или null.</summary>
    public async Task<T?> NextOrNullAsync(TimeSpan timeout)
    {
        try
        {
            return await NextAsync(timeout);
        }
        catch (TimeoutException)
        {
            return null;
        }
    }

    /// <summary>Все сообщения до паузы заданной длины.</summary>
    public async Task<List<T>> DrainAsync(TimeSpan quiet)
    {
        var messages = new List<T>();
        while (await NextOrNullAsync(quiet) is { } message)
        {
            messages.Add(message);
        }

        return messages;
    }

    /// <summary>Все сообщения за отведённое время: для потока, который не закрывается.</summary>
    public async Task<List<T>> CollectAsync(TimeSpan window)
    {
        var messages = new List<T>();
        var deadline = Environment.TickCount64 + window.TotalMilliseconds;
        while (Environment.TickCount64 < deadline && await NextOrNullAsync(TimeSpan.FromMilliseconds(deadline - Environment.TickCount64)) is { } message)
        {
            messages.Add(message);
        }

        return messages;
    }
}
