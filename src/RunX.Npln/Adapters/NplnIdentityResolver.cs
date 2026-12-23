using System.Text;
using Grpc.Core;
using Nn.Npln.Auth.V1;
using Nn.Npln.Errdetails;
using RunX.ConsoleServices.Domain;
using RunX.ConsoleServices.Ports;
using RunX.Npln.Domain;
using RunX.Npln.Ports;

namespace RunX.Npln.Adapters;

/// <summary>
/// Тождество игрока по токену, который игра предъявляет при входе в тенант. Токен выдаёт сервер аккаунтов
/// для консоли, поэтому подпись проверяется его ключом. Профиль без привязки к аккаунту RunX не входит:
/// игра показывает предложение привязать аккаунт, а не ошибку сети.
/// </summary>
public sealed class NplnIdentityResolver(ITokenSigner tokenSigner, INplnPlayerDirectory directory, TimeProvider clock)
{
    private static readonly TimeSpan ClockSkew = TimeSpan.FromSeconds(60);

    public async Task<NplnPlayer> RequireAsync(string? idToken, NplnTenant tenant, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(idToken))
        {
            throw NplnErrors.PermissionDenied("no id token: link a RunX account to the console profile");
        }

        JsonWebToken parsed;
        try
        {
            parsed = JsonWebToken.Parse(idToken);
        }
        catch (FormatException)
        {
            throw NplnErrors.PermissionDenied("id token is malformed");
        }

        if (!tokenSigner.Verify(Encoding.ASCII.GetBytes(parsed.SigningInput), parsed.Signature.Span))
        {
            throw NplnErrors.PermissionDenied("id token signature is not ours");
        }

        var identity = NplnExternalIdentity.FromPayload(parsed.Payload)
            ?? throw NplnErrors.PermissionDenied("id token carries no console profile");
        var now = clock.GetUtcNow();
        if (identity.ExpiresAt < now - ClockSkew)
        {
            throw NplnErrors.Unauthenticated("id token expired", NError.Types.UnauthenticatedDetailCode.UnauthenticatedTokenExpired);
        }

        if (!string.Equals(identity.ApplicationId, tenant.ApplicationId, StringComparison.OrdinalIgnoreCase))
        {
            throw NplnErrors.Unauthenticated("id token was issued for another title", NError.Types.UnauthenticatedDetailCode.UnauthenticatedApplicationNotPermitted);
        }

        return await directory.FindByExternalIdAsync(identity.ExternalId, cancellationToken).ConfigureAwait(false)
            ?? throw NplnErrors.Unauthenticated("console profile is not linked to a RunX account", NError.Types.UnauthenticatedDetailCode.UnauthenticatedInvalidAccount);
    }
}
