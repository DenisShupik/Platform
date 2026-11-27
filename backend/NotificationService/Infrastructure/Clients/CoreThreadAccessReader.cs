using CoreService.Domain.ValueObjects;
using CoreService.Infrastructure.Grpc.Client;
using CoreService.Infrastructure.Grpc.Contracts;
using Grpc.Core;
using NotificationService.Application.Dtos;
using NotificationService.Application.Interfaces;
using Shared.Domain.Abstractions;
using Shared.Domain.ValueObjects;

namespace NotificationService.Infrastructure.Clients;

public sealed class CoreThreadAccessReader(CoreServiceGrpcClient coreService) : IThreadAccessReader
{
    public async ValueTask<bool> CanReadAsync(
        ThreadId threadId,
        UserId actorId,
        CancellationToken cancellationToken)
    {
        try
        {
            await coreService.GetThreadAsync(new GetThreadRequest
            {
                ThreadId = threadId,
                RequestedBy = new RequestedByActor { UserId = actorId }
            }, cancellationToken);
            return true;
        }
        catch (RpcException exception) when (exception.StatusCode is StatusCode.NotFound or StatusCode.PermissionDenied)
        {
            return false;
        }
    }

    public async ValueTask<Dictionary<ThreadId, ThreadSummaryDto>> GetReadableAsync(
        IReadOnlyCollection<ThreadId> threadIds,
        UserId actorId,
        CancellationToken cancellationToken)
    {
        if (threadIds.Count == 0) return [];

        var response = await coreService.GetThreadsAsync(CreateThreadsRequest(threadIds, actorId), cancellationToken);
        return response.Threads.ToDictionary(static thread => thread.ThreadId, Map);
    }

    public async ValueTask<Dictionary<ThreadId, ThreadTitle>> GetReadableTitlesAsync(
        IReadOnlyCollection<ThreadId> threadIds,
        UserId actorId,
        CancellationToken cancellationToken)
    {
        if (threadIds.Count == 0) return [];

        var response = await coreService.GetReadableThreadTitlesAsync(CreateThreadsRequest(threadIds, actorId),
            cancellationToken);
        return response.Threads.ToDictionary(static thread => thread.ThreadId, static thread => thread.Title);
    }

    public async ValueTask<IReadOnlyCollection<ThreadId>> GetReadableIdsAsync(
        IReadOnlyCollection<ThreadId> threadIds,
        UserId actorId,
        CancellationToken cancellationToken)
    {
        if (threadIds.Count == 0) return [];

        var response = await coreService.GetReadableThreadIdsAsync(CreateThreadsRequest(threadIds, actorId),
            cancellationToken);
        return response.ThreadIds;
    }

    private static GetThreadsRequest CreateThreadsRequest(
        IReadOnlyCollection<ThreadId> threadIds,
        UserId actorId) => new()
        {
            ThreadIds = new IdSet<ThreadId, Guid>(threadIds),
            RequestedBy = new RequestedByActor { UserId = actorId }
        };

    private static ThreadSummaryDto Map(GetThreadResponse thread) => new()
    {
        ThreadId = thread.ThreadId,
        CategoryId = thread.CategoryId,
        Title = thread.Title,
        CreatedBy = thread.CreatedBy
                    ?? throw new InvalidOperationException("CoreService returned a thread without its creator."),
        CreatedAt = thread.CreatedAt,
        State = thread.State,
        PostCount = thread.PostCount,
        LastHeaderPostId = null
    };
}
