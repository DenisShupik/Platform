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
    public async ValueTask<GetThreadsResponse> GetThreadsAsync(GetThreadsRequest request, CallContext context = default) =>
        new(await ReadThreadsAsync<GetThreadResponse>(request, context));

    [Authorize(Policy = AuthenticationPolicies.NotificationServiceInternalApi)]
    public async ValueTask<GetReadableThreadTitlesResponse> GetReadableThreadTitlesAsync(GetThreadsRequest request,
        CallContext context = default) =>
        new(await ReadThreadsAsync<ReadableThreadTitle>(request, context));

    [Authorize(Policy = AuthenticationPolicies.NotificationServiceInternalApi)]
    public async ValueTask<GetReadableThreadIdsResponse> GetReadableThreadIdsAsync(GetThreadsRequest request,
        CallContext context = default)
    {
        var httpContext = context.ServerCallContext?.GetHttpContext() ?? throw new Exception("Internal server error");
        var handler = httpContext.RequestServices.GetRequiredService<GetReadableThreadIdsQueryHandler>();
        var query = new GetReadableThreadIdsQuery
        {
            ThreadIds = request.ThreadIds,
            QueriedBy = ResolveActor(request.RequestedBy)
        };

        return new GetReadableThreadIdsResponse(await handler.HandleAsync(query, context.CancellationToken));
    }

    private static Task<List<T>> ReadThreadsAsync<T>(GetThreadsRequest request, CallContext context) where T : notnull
    {
        var httpContext = context.ServerCallContext?.GetHttpContext() ?? throw new Exception("Internal server error");
        var handler = httpContext.RequestServices.GetRequiredService<GetReadableThreadsQueryHandler<T>>();
        var query = new GetReadableThreadsQuery<T>
        {
            ThreadIds = request.ThreadIds,
            QueriedBy = ResolveActor(request.RequestedBy)
        };

        return handler.HandleAsync(query, context.CancellationToken);
    }
}
