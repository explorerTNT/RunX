using Google.Protobuf;
using Grpc.Core;
using Nn.Npln.Errdetails;

namespace RunX.Npln.Adapters;

/// <summary>
/// Ошибка NPLN: статус gRPC плюс подробность nn.npln.errdetails.NError. Игра реагирует на код подробности,
/// поэтому ответ без подробности не отдаётся. Подробность уходит трейлером, как у настоящего сервера.
/// </summary>
public static class NplnErrors
{
    private const string DetailsTrailer = "grpc-status-details-bin";

    public static RpcException Unimplemented(string method) =>
        Of(StatusCode.Unimplemented, new NError { UnimplementedDetailCode = NError.Types.UnimplementedDetailCode.UnimplementedGeneric }, $"method {method} not implemented");

    public static RpcException Unauthenticated(string message, NError.Types.UnauthenticatedDetailCode code = NError.Types.UnauthenticatedDetailCode.UnauthenticatedGeneric) =>
        Of(StatusCode.Unauthenticated, new NError { UnauthenticatedDetailCode = code }, message);

    public static RpcException PermissionDenied(string message) =>
        Of(StatusCode.PermissionDenied, new NError { PermissionDeniedDetailCode = NError.Types.PermissionDeniedDetailCode.PermissionDeniedGeneric }, message);

    /// <summary>Отсутствующий ресурс. Заголовки до этого уже отправлены, иначе игра не продолжает работу.</summary>
    public static RpcException NotFound(string kind, string name) =>
        Of(StatusCode.NotFound, new NError { NotFoundDetailCode = NError.Types.NotFoundDetailCode.NotFoundGeneric }, $"NotFound. reason: \"{kind}:\"{name}\" Not Found");

    public static RpcException Of(StatusCode code, NError error, string message)
    {
        if (string.IsNullOrEmpty(error.TraceId))
        {
            error.TraceId = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        }

        var status = new Google.Rpc.Status
        {
            Code = (int)code,
            Message = message,
            Details = { Google.Protobuf.WellKnownTypes.Any.Pack(error) },
        };
        return new RpcException(new Status(code, message), new Metadata { { DetailsTrailer, status.ToByteArray() } });
    }
}
