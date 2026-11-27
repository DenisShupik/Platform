using Grpc.Core;
using Microsoft.AspNetCore.Authorization;
using ProtoBuf.Grpc;
using Shared.Presentation.Authorization;
using UserService.Application.UseCases;
using UserService.Infrastructure.Grpc.Contracts;

namespace UserService.Presentation.Grpc;

public sealed partial class GrpcUserService
{
    [Authorize(Policy = AuthenticationPolicies.UserDirectoryInternalApi)]
    public async ValueTask<GetUsersResponse> GetUsersAsync(GetUsersRequest request, CallContext context = default)
    {
        var cancellationToken = context.CancellationToken;
        var httpContext = context.ServerCallContext?.GetHttpContext() ?? throw new Exception("Internal server error");
        var query = new GetUsersBulkQuery<GetUserResponse>
        {
            UserIds = request.UserIds
        };
        var handler = httpContext.RequestServices.GetRequiredService<GetUsersBulkQueryHandler<GetUserResponse>>();
        var result = await handler.HandleAsync(query, cancellationToken);

        var response = new GetUsersResponse();
        var users = response.Users;
        foreach (var (_, value) in result)
        {
            if (!value.TryGetValue(out var user)) continue;
            if (users.Count == 0) users.Capacity = result.Count;
            users.Add(user);
        }

        return response;
    }
}
