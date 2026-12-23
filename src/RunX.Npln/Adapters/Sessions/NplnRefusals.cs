using Grpc.Core;
using Nn.Npln.Errdetails;
using RunX.Npln.Domain.Sessions;

namespace RunX.Npln.Adapters.Sessions;

/// <summary>
/// Перевод отказа домена в статус gRPC с подробностью NError. Игра читает код подробности,
/// поэтому каждая причина получает свой код: полная комната, неверный пароль и удалённая комната
/// различаются игрой.
/// </summary>
public static class NplnRefusals
{
    public static RpcException ToRpc(NplnSessionRefusal refusal) => refusal.Reason switch
    {
        NplnRefusal.InvalidArgument => Of(
            StatusCode.InvalidArgument,
            new NError { InvalidArgumentDetailCode = NError.Types.InvalidArgumentDetailCode.InvalidArgumentGeneric },
            refusal.Message),
        NplnRefusal.Unauthenticated => NplnErrors.Unauthenticated(refusal.Message),
        NplnRefusal.PermissionDenied => NplnErrors.PermissionDenied(refusal.Message),
        NplnRefusal.NotFound => NplnErrors.NotFound(refusal.Kind ?? "Resource", refusal.Resource ?? string.Empty),
        NplnRefusal.Expired => Of(
            StatusCode.Aborted,
            new NError { AbortedDetailCode = NError.Types.AbortedDetailCode.AbortedGameSessionExpired },
            refusal.Message),
        NplnRefusal.Full => Of(
            StatusCode.FailedPrecondition,
            new NError { FailedPreconditionDetailCode = NError.Types.FailedPreconditionDetailCode.FailedPreconditionGameSessionIsFull },
            refusal.Message),
        NplnRefusal.WrongPassword => Of(
            StatusCode.PermissionDenied,
            new NError { PermissionDeniedDetailCode = NError.Types.PermissionDeniedDetailCode.PermissionDeniedGameSessionWrongPassword },
            refusal.Message),
        NplnRefusal.Closed or NplnRefusal.FailedPrecondition or NplnRefusal.NotConfigured => Of(
            StatusCode.FailedPrecondition,
            new NError { FailedPreconditionDetailCode = NError.Types.FailedPreconditionDetailCode.FailedPreconditionGeneric },
            refusal.Message),
        _ => NplnErrors.PermissionDenied(refusal.Message),
    };

    /// <summary>Серверу не хватает настройки, чтобы ответить: игра получает явный отказ, а не пустой набор.</summary>
    public static NplnSessionRefusal NotConfigured(string what) =>
        new(NplnRefusal.NotConfigured, "The " + what + " is not configured on the server.");

    public static NplnSessionRefusal Missing(string kind, string resource) =>
        new(NplnRefusal.NotFound, kind + " is not found", kind, resource);

    /// <summary>Имя ресурса не разобралось: игра разбирает имена само и падает на неразобранном, поэтому ответ строгий.</summary>
    public static NplnSessionRefusal Malformed(string what, string? name) =>
        new(NplnRefusal.InvalidArgument, "the " + what + " name is malformed", "Resource", name ?? string.Empty);

    private static RpcException Of(StatusCode status, NError error, string message) => NplnErrors.Of(status, error, message);
}
