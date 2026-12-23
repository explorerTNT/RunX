using Grpc.Core;
using Nn.Npln.Errdetails;
using RunX.Npln.Domain.Content;

namespace RunX.Npln.Adapters.Content;

/// <summary>
/// Отказ домена записей игрока становится ответом NPLN с подробностью NError. Игра читает код
/// подробности, поэтому домен сообщает причину отказа, а здесь она получает статус и код.
/// </summary>
public static class NplnContentErrors
{
    /// <summary>Выполняет обработчик и переводит отказ домена в ответ NPLN.</summary>
    public static async Task<T> AnswerAsync<T>(Func<Task<T>> call)
    {
        try
        {
            return await call().ConfigureAwait(false);
        }
        catch (NplnContentException exception)
        {
            throw Translate(exception);
        }
    }

    /// <summary>То же для обработчика без ответного сообщения.</summary>
    public static async Task AnswerAsync(Func<Task> call)
    {
        try
        {
            await call().ConfigureAwait(false);
        }
        catch (NplnContentException exception)
        {
            throw Translate(exception);
        }
    }

    public static RpcException Translate(NplnContentException exception) => exception.Reason switch
    {
        NplnContentException.Problem.NotFound => NplnErrors.NotFound(exception.Kind!, exception.Resource!),
        NplnContentException.Problem.PermissionDenied => NplnErrors.PermissionDenied(exception.Message),
        NplnContentException.Problem.InvalidArgument => Of(StatusCode.InvalidArgument, error => error.InvalidArgumentDetailCode = NError.Types.InvalidArgumentDetailCode.InvalidArgumentGeneric, exception.Message),
        NplnContentException.Problem.AlreadyExists => Of(StatusCode.AlreadyExists, error => error.AlreadyExistsDetailCode = NError.Types.AlreadyExistsDetailCode.AlreadyExistsGeneric, exception.Message),
        NplnContentException.Problem.FailedPrecondition => Of(StatusCode.FailedPrecondition, error => error.FailedPreconditionDetailCode = NError.Types.FailedPreconditionDetailCode.FailedPreconditionGeneric, exception.Message),
        NplnContentException.Problem.ResourceExhausted => Of(StatusCode.ResourceExhausted, error => error.ResourceExhaustedDetailCode = NError.Types.ResourceExhaustedDetailCode.ResourceExhaustedGeneric, exception.Message),
        _ => Of(StatusCode.Unimplemented, error => error.UnimplementedDetailCode = NError.Types.UnimplementedDetailCode.UnimplementedGeneric, exception.Message),
    };

    private static RpcException Of(StatusCode status, Action<NError> detail, string message)
    {
        var error = new NError();
        detail(error);
        return NplnErrors.Of(status, error, message);
    }
}
