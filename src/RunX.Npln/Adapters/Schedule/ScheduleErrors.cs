using Google.Protobuf;
using Grpc.Core;
using Nn.Npln.Errdetails;

namespace RunX.Npln.Adapters;

/// <summary>Отказы группы расписаний, для которых у каркаса нет готового метода. Игра читает код подробности.</summary>
internal static class ScheduleErrors
{
    public static RpcException FailedPrecondition(string message) =>
        NplnErrors.Of(StatusCode.FailedPrecondition, new NError { FailedPreconditionDetailCode = NError.Types.FailedPreconditionDetailCode.FailedPreconditionGeneric }, message);

    public static RpcException InvalidArgument(string message) =>
        NplnErrors.Of(StatusCode.InvalidArgument, new NError { InvalidArgumentDetailCode = NError.Types.InvalidArgumentDetailCode.InvalidArgumentGeneric }, message);
}
