using Grpc.Core;
using RunX.Npln.Domain;
using RunX.Npln.Ports;

namespace RunX.Npln.Adapters;

/// <summary>Доступ к вызывающему игроку из обработчика службы.</summary>
public static class NplnCalls
{
    /// <summary>Ключ, по которому перехватчик кладёт сведения о вызове в контекст HTTP.</summary>
    public const string CallItemKey = "RunX.Npln.Call";

    /// <summary>Вызов без требования входа: тенант известен всегда, игрок может отсутствовать.</summary>
    public static NplnCall From(ServerCallContext context) =>
        context.GetHttpContext()?.Items[CallItemKey] as NplnCall
        ?? throw NplnErrors.Unauthenticated("the call carries no tenant");

    /// <summary>Вызов, для которого нужен вход: без проверенного токена отвечает отказом входа.</summary>
    public static NplnCall RequireUser(ServerCallContext context)
    {
        var call = From(context);
        return call.IsAuthenticated
            ? call
            : throw NplnErrors.Unauthenticated("no bearer token for this call", Nn.Npln.Errdetails.NError.Types.UnauthenticatedDetailCode.UnauthenticatedTokenInvalid);
    }

    /// <summary>Игрок вызывающего профиля. null, если профиль больше не привязан к аккаунту RunX.</summary>
    public static async Task<NplnPlayer?> PlayerAsync(ServerCallContext context, INplnPlayerDirectory directory, CancellationToken cancellationToken)
    {
        var call = RequireUser(context);
        return await directory.FindByExternalIdAsync(call.ExternalId!, cancellationToken).ConfigureAwait(false);
    }
}
