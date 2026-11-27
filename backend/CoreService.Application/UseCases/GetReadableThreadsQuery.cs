using CoreService.Application.Interfaces;
using CoreService.Domain.ValueObjects;
using Shared.Application.Interfaces;
using Shared.Domain.Abstractions;
using Shared.Domain.ValueObjects;

namespace CoreService.Application.UseCases;

public sealed class GetReadableThreadsQuery<T> : IQuery<List<T>> where T : notnull
{
    public required IdSet<ThreadId, Guid> ThreadIds { get; init; }
    public required ActorContext? QueriedBy { get; init; }
}

public sealed class GetReadableThreadsQueryHandler<T>(IThreadReadRepository repository)
    : IQueryHandler<GetReadableThreadsQuery<T>, List<T>> where T : notnull
{
    public Task<List<T>> HandleAsync(GetReadableThreadsQuery<T> query, CancellationToken cancellationToken) =>
        repository.GetReadableAsync(query, cancellationToken);
}
