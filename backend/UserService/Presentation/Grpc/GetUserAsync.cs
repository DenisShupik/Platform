using Grpc.Core;
using Microsoft.AspNetCore.Authorization;
using ProtoBuf.Grpc;
using Shared.Presentation.Authorization;
using UserService.Application.UseCases;
using UserService.Infrastructure.Grpc.Contracts;

namespace UserService.Presentation.Grpc;

public sealed partial class GrpcUserService
{
    [Authorize(Policy = AuthenticationPolicies.CoreServiceInternalApi)]
    public async ValueTask<GetUserResponse> GetUserAsync(GetUserRequest request, CallContext context = default)
    {
        var cancellationToken = context.CancellationToken;
        var httpContext = context.ServerCallContext?.GetHttpContext() ?? throw new Exception("Internal server error");
        var query = new GetUserQuery<GetUserResponse>
        {
            UserId = request.UserId
        };
        var handler = httpContext.RequestServices.GetRequiredService<GetUserQueryHandler<GetUserResponse>>();
        var response = await handler.HandleAsync(query, cancellationToken);

        return response.Match<GetUserResponse>(
            user => user,
            userNotFound => throw userNotFound.GetRpcException()
        );
    }
}
