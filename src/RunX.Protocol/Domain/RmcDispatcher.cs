using System.Collections.Concurrent;
using RunX.Protocol.Ports;

namespace RunX.Protocol.Domain;

/// <summary>
/// Диспетчер запросов RMC: разбирает сообщение, извещает хук <see cref="NexServer.OnRmc"/>
/// и передаёт запрос обработчику, зарегистрированному по номеру протокола.
/// </summary>
/// <remarks>
/// Тело запроса и исключения обработчиков не попадают в журнал. Исключение обработчика
/// превращается в ответ с кодом ошибки, чтобы сбой одного метода не оставлял клиента
/// в ожидании ответа.
/// </remarks>
public sealed class RmcDispatcher
{
    private readonly NexServer _server;
    private readonly ConcurrentDictionary<ushort, IRmcHandler> _handlers = new();

    /// <summary>Создаёт диспетчер, который пользуется сервисами и хуками сервера.</summary>
    public RmcDispatcher(NexServer server)
    {
        ArgumentNullException.ThrowIfNull(server);
        _server = server;
    }

    /// <summary>Регистрирует обработчик запросов протокола с заданным номером, заменяя прежний.</summary>
    public void Register(ushort protocol, IRmcHandler handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        _handlers[protocol] = handler;
    }

    /// <summary>Разбирает полезную нагрузку сообщения RMC и отправляет ответ, если он есть.</summary>
    public async Task DispatchAsync(
        NexConnection connection,
        ReadOnlyMemory<byte> payload,
        CancellationToken cancellationToken)
    {
        var services = _server.Services;
        var parsed = services.RmcDecoder.Parse(services.Settings, payload);
        if (parsed.Error is not null)
        {
            _server.Log(
                ProtocolLogLevel.Warning, connection, $"сообщение RMC не разобрано ({parsed.Error.GetType().Name}).");
            return;
        }

        var request = parsed.Message;

        // Ответы клиента серверу не нужны: сервер не ждёт ответов на свои запросы.
        if (request is null || request.Mode != RmcMode.Request)
        {
            return;
        }

        _server.NotifyRmc(connection, request);
        var response = await HandleAsync(connection, request, cancellationToken);
        if (response is not null)
        {
            await connection.SendRmcAsync(response, cancellationToken);
        }
    }

    // Подбирает ответ: обработчик протокола, отказ с кодом или код при исключении обработчика.
    private async Task<RmcMessage?> HandleAsync(
        NexConnection connection,
        RmcMessage request,
        CancellationToken cancellationToken)
    {
        var settings = _server.Services.Settings;
        if (!_handlers.TryGetValue(request.Protocol, out var handler) || handler is null)
        {
            // Отказ говорит, какой метод не обрабатывается: иначе его долго ищут по логам.
            _server.Log(
                ProtocolLogLevel.Warning,
                connection,
                $"метод {request.Method} протокола 0x{request.Protocol:X2} не обрабатывается "
                    + $"(номер вызова {request.CallId}, тело {request.Body.Length} байт).");
            return RmcMessage.CreateNotImplemented(settings, request.Protocol, request.CallId);
        }

        try
        {
            return await handler.HandleAsync(connection, request, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _server.Log(
                ProtocolLogLevel.Warning,
                connection,
                $"обработчик протокола 0x{request.Protocol:X2} выбросил исключение {ex.GetType().Name}.");
            return RmcMessage.CreateError(
                settings, request.Protocol, request.CallId, ResultCodes.CoreUnknown);
        }
    }
}
