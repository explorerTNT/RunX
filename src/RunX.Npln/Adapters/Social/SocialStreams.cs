using Grpc.Core;
using Nn.Npln.Errdetails;

namespace RunX.Npln.Adapters;

/// <summary>
/// Общий срок жизни потока службы: до ухода клиента или до остановки хоста, что раньше.
/// Остановка хоста завершает вызов ответом Cancelled, а не необработанной отменой: так клиент видит
/// понятный статус, журнал получает одну строку отказа, а присутствие и подписки снимаются в finally цикла.
/// </summary>
internal static class SocialStreams
{
    public static async Task HoldAsync(Func<CancellationToken, Task> loop, SocialStreamLifetime lifetime, ServerCallContext context)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(context.CancellationToken, lifetime.Stopping);
        try
        {
            await loop(stop.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (lifetime.Stopping.IsCancellationRequested && !context.CancellationToken.IsCancellationRequested)
        {
            throw NplnErrors.Of(StatusCode.Cancelled, new NError { CancelledDetailCode = NError.Types.CancelledDetailCode.CancelledGeneric }, "the server is stopping");
        }
    }
}
