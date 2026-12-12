using RunX.Protocol;
using RunX.Protocol.Domain;
using RunX.Protocol.Ports;

namespace RunX.IntegrationTests.Support;

/// <summary>
/// Обработчик, который читает из тела запроса структуру в рамке, то есть вложенный поток,
/// и отвечает её полями. Порченый вложенный поток отвергается ошибкой аргумента.
/// </summary>
internal sealed class StructureReadingHandler : IRmcHandler
{
    /// <inheritdoc />
    public ValueTask<RmcMessage?> HandleAsync(
        NexConnection connection,
        RmcMessage request,
        CancellationToken cancellationToken)
    {
        var services = ProtocolModule.CreateServices(request.Settings);
        var reader = services.Streams.CreateReader(request.Body, request.Settings);
        var range = new ResultRange();
        reader.ReadStructure(range);

        if (reader.HasError)
        {
            return new ValueTask<RmcMessage?>(
                RmcMessage.CreateError(request.Settings, request.Protocol, request.CallId, ResultCodes.CoreInvalidArgument));
        }

        var writer = services.Streams.CreateWriter(request.Settings);
        writer.WriteU32(range.Offset);
        writer.WriteU32(range.Size);
        return new ValueTask<RmcMessage?>(
            RmcMessage.CreateSuccess(request.Settings, request.Protocol, request.Method, request.CallId, writer.ToArray()));
    }
}
