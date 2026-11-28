using CoreService.Application.Dtos;
using CoreService.Application.Interfaces;
using CoreService.Domain.Errors;
using CoreService.Domain.ValueObjects;
using Shared.Application.Abstractions;
using Shared.Application.Interfaces;
using Shared.Application.ValueObjects;
using Shared.Domain.Abstractions.Errors;
using Shared.Domain.Abstractions.Results;
using Shared.Domain.ValueObjects;

namespace CoreService.Application.UseCases;

using QueryResult = Result<SearchResultsDto, InvalidSearchCursorError, InvalidSearchPaginationError>;

public enum SearchQuerySortType : byte
{
    Relevance = 0,
    Newest = 1
}

public sealed class SearchQuery : SingleSortPagedQuery<QueryResult, SearchQuerySortType>
{
    public required SearchTerm Term { get; init; }
    public required SearchResultType? Type { get; init; }
    public required SearchCursor? Cursor { get; init; }
    public required ActorContext? QueriedBy { get; init; }
}

public sealed class SearchQueryHandler : IQueryHandler<SearchQuery, QueryResult>
{
    private static readonly Task<QueryResult> InvalidPagination =
        Task.FromResult<QueryResult>(InvalidSearchPaginationError.Instance);

    private readonly ISearchReadRepository _repository;

    public SearchQueryHandler(ISearchReadRepository repository)
    {
        _repository = repository;
    }

    public Task<QueryResult> HandleAsync(
        SearchQuery query,
        CancellationToken cancellationToken)
    {
        if (query.Cursor is not null && query.Offset != PaginationOffset.Default)
            return InvalidPagination;

        return _repository.SearchAsync(query, cancellationToken);
    }
}
