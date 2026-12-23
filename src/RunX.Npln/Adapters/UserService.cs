using Grpc.Core;
using Nn.Npln.Auth.V1;
using RunX.Npln.Domain;
using RunX.Npln.Ports;

namespace RunX.Npln.Adapters;

/// <summary>Служба nn.npln.auth.v1.UserService: справочник игроков тенанта по внешним и коротким идентификаторам.</summary>
public sealed class UserDirectoryService(NplnTenant tenant, INplnUserRegistry registry) : UserService.UserServiceBase
{
    public override Task<User> GetUser(GetUserRequest request, ServerCallContext context)
    {
        var call = NplnCalls.RequireUser(context);
        var userName = NplnNames.LastSegment(request.Name);
        if (userName.Length == 0 || userName == "current")
        {
            userName = call.UserName!;
        }

        return Task.FromResult(new User { Name = call.TenantResourceName + "/users/" + userName, ShortId = registry.ShortId(userName) });
    }

    public override Task<QueryUserExternalIdsResponse> QueryUserExternalIds(QueryUserExternalIdsRequest request, ServerCallContext context)
    {
        var call = NplnCalls.RequireUser(context);
        var tenantResource = NplnNames.ResolveTenant(request.Tenant, tenant);
        var response = new QueryUserExternalIdsResponse();
        switch (request.ConditionCase)
        {
            case QueryUserExternalIdsRequest.ConditionOneofCase.ExternalIdCondition:
                foreach (var userName in request.ExternalIdCondition.Users)
                {
                    var player = registry.FindByUserName(NplnNames.LastSegment(userName));
                    if (player is null)
                    {
                        continue;
                    }

                    response.UserExternalIds.Add(new UserExternalId
                    {
                        User = tenantResource + "/users/" + player.UserName,
                        ExternalId = new ExternalId { Type = ExternalIdType.NsaId, Id = player.ExternalId },
                    });
                }

                break;

            case QueryUserExternalIdsRequest.ConditionOneofCase.UserCondition:
                foreach (var externalId in request.UserCondition.ExternalIds)
                {
                    var player = registry.FindByExternalId(externalId.Id);
                    if (player is null)
                    {
                        continue;
                    }

                    response.UserExternalIds.Add(new UserExternalId
                    {
                        User = tenantResource + "/users/" + player.UserName,
                        ExternalId = externalId,
                    });
                }

                break;
        }

        return Task.FromResult(response);
    }

    public override Task<QueryUserShortIdsResponse> QueryUserShortIds(QueryUserShortIdsRequest request, ServerCallContext context)
    {
        _ = NplnCalls.RequireUser(context);
        var response = new QueryUserShortIdsResponse();
        switch (request.ConditionCase)
        {
            case QueryUserShortIdsRequest.ConditionOneofCase.UserIds:
                foreach (var name in request.UserIds.Ids)
                {
                    var userName = NplnNames.LastSegment(name);
                    if (userName.Length == 0)
                    {
                        continue;
                    }

                    response.UserShortIds.Add(new QueryUserShortIdsResponse.Types.UserShortId { UserId = userName, ShortId = registry.ShortId(userName) });
                }

                break;

            case QueryUserShortIdsRequest.ConditionOneofCase.ShortIds:
                foreach (var shortId in request.ShortIds.Ids)
                {
                    var player = registry.FindByShortId(shortId);
                    if (player is null)
                    {
                        continue;
                    }

                    response.UserShortIds.Add(new QueryUserShortIdsResponse.Types.UserShortId { UserId = player.UserName, ShortId = shortId });
                }

                break;
        }

        return Task.FromResult(response);
    }
}
