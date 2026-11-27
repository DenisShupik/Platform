using Grpc.Core;
using Mapster;
using Microsoft.AspNetCore.Authorization;
using ProtoBuf.Grpc;
using Shared.Presentation.Authorization;
using UserService.Application.Dtos;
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
        var query = new GetUsersBulkQuery<UserDto>
        {
            UserIds = request.UserIds
        };
        var handler = httpContext.RequestServices.GetRequiredService<GetUsersBulkQueryHandler<UserDto>>();
        var result = await handler.HandleAsync(query, cancellationToken);

        var users = new List<GetUserResponse>();
        foreach (var value in result.Values)
        {
            if (value.TryGetValue(out var userDto))
            {
                users.Add(userDto.Adapt<GetUserResponse>());
            }
        }

        return new GetUsersResponse
        {
            Users = users
        };
    }
}
