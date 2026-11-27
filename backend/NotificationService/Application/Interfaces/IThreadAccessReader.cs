using CoreService.Domain.ValueObjects;
using NotificationService.Application.Dtos;
using Shared.Domain.ValueObjects;

namespace NotificationService.Application.Interfaces;

public interface IThreadAccessReader
{
    ValueTask<bool> CanReadAsync(
        ThreadId threadId,
        UserId actorId,
        CancellationToken cancellationToken);

    ValueTask<Dictionary<ThreadId, ThreadSummaryDto>> GetReadableAsync(
        IReadOnlyCollection<ThreadId> threadIds,
        UserId actorId,
        CancellationToken cancellationToken);

    ValueTask<Dictionary<ThreadId, ThreadTitle>> GetReadableTitlesAsync(
        IReadOnlyCollection<ThreadId> threadIds,
        UserId actorId,
        CancellationToken cancellationToken);

    ValueTask<IReadOnlyCollection<ThreadId>> GetReadableIdsAsync(
        IReadOnlyCollection<ThreadId> threadIds,
        UserId actorId,
        CancellationToken cancellationToken);
}
