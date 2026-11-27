using CoreService.Application.Interfaces;
using CoreService.Domain.ValueObjects;
using Shared.Application.Interfaces;
using Shared.Domain.Abstractions;
using Shared.Domain.ValueObjects;

namespace CoreService.Application.UseCases;

public sealed class GetReadableThreadIdsQuery : IQuery<List<ThreadId>>
{
    public required IdSet<ThreadId, Guid> ThreadIds { get; init; }
    public required ActorContext? QueriedBy { get; init; }
}

public sealed class GetReadableThreadIdsQueryHandler(IThreadReadRepository repository)
    : IQueryHandler<GetReadableThreadIdsQuery, List<ThreadId>>
{
    public Task<List<ThreadId>> HandleAsync(GetReadableThreadIdsQuery query, CancellationToken cancellationToken) =>
        repository.GetReadableIdsAsync(query, cancellationToken);
}
