using CoreService.Application.UseCases;
using CoreService.Infrastructure.Grpc.Contracts;
using Grpc.Core;
using Microsoft.AspNetCore.Authorization;
using ProtoBuf.Grpc;
using Shared.Presentation.Authorization;

namespace CoreService.Presentation.Grpc;

public sealed partial class GrpcCoreService
{
    [Authorize(Policy = AuthenticationPolicies.NotificationServiceInternalApi)]
    public async ValueTask<GetThreadResponse> GetThreadAsync(GetThreadRequest request, CallContext context = default)
    {
        var cancellationToken = context.CancellationToken;
        var httpContext = context.ServerCallContext?.GetHttpContext() ?? throw new Exception("Internal server error");

        var query = new GetThreadQuery<GetThreadResponse>
        {
            ThreadId = request.ThreadId,
            QueriedBy = ResolveActor(request.RequestedBy)
        };

        var handler = httpContext.RequestServices.GetRequiredService<GetThreadQueryHandler<GetThreadResponse>>();
        var response = await handler.HandleAsync(query, cancellationToken);

        return response.Match<GetThreadResponse>(
            thread => thread,
            error => throw error.GetRpcException(),
            error => throw error.GetRpcException()
        );
    }
}
