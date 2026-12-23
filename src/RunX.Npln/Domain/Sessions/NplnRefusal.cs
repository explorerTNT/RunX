namespace RunX.Npln.Domain.Sessions;

/// <summary>Причина отказа в службах комнат. Адаптер переводит её в статус gRPC с подробностью NError.</summary>
public enum NplnRefusal
{
    InvalidArgument,
    Unauthenticated,
    PermissionDenied,
    NotFound,
    Expired,
    Full,
    WrongPassword,
    Closed,
    FailedPrecondition,
    NotConfigured,
}
