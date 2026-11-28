using CoreService.Application.Interfaces;
using CoreService.Application.UseCases;
using CoreService.Domain.Entities;
using CoreService.Domain.Errors;
using CoreService.Domain.ValueObjects;
using CoreService.Infrastructure.Persistence.Extensions;
using LinqToDB;
using LinqToDB.EntityFrameworkCore;
using Mapster;
using Shared.Domain.Abstractions.Errors;
using Shared.Domain.Abstractions.Results;
using Shared.Domain.Extensions;
using Shared.Domain.ValueObjects;
using Shared.Infrastructure.Extensions;
using Shared.Infrastructure.Generator;
using Shared.Infrastructure.Persistence.Abstractions;

namespace CoreService.Infrastructure.Persistence.Repositories;

[GenerateApplySort(typeof(GetForumsPagedQuery<>), typeof(Forum))]
internal static partial class ForumReadRepositoryExtensions;

public sealed class ForumReadRepository : IForumReadRepository
{
    private readonly ReadApplicationDbContext _dbContext;

    public ForumReadRepository(ReadApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Result<AuthorizationScope, ForumNotFoundError>> GetAuthorizationScopeAsync(
        ForumId forumId,
        CancellationToken cancellationToken)
    {
        var exists = await _dbContext.Forums
            .Where(forum => forum.ForumId == forumId)
            .AnyAsyncLinqToDB(cancellationToken);

        return exists
            ? AuthorizationScope.Forum(forumId)
            : ForumNotFoundError.Instance;
    }

    public async Task<Result<T, ForumNotFoundError>> GetOneAsync<T>(
        GetForumQuery<T> query, CancellationToken cancellationToken)
        where T : notnull
    {
        var row = await _dbContext.Forums
            .WhereCanRead(_dbContext, query.QueriedBy, DateTime.UtcNow)
            .Where(e => e.ForumId == query.ForumId)
            .ProjectToType<T>()
            .WithRowPresence()
            .FirstOrDefaultAsyncLinqToDB(cancellationToken);

        return row.Exists ? row.Value : ForumNotFoundError.Instance;
    }

    public Task<Dictionary<ForumId, Result<T, ForumNotFoundError>>> GetBulkAsync<T>(
        GetForumsBulkQuery<T> query, CancellationToken cancellationToken)
        where T : notnull
    {
        return (
                from id in _dbContext.ToTvcLinqToDb(query.ForumIds)
                from f in _dbContext.Forums
                    .WhereCanRead(_dbContext, query.QueriedBy, DateTime.UtcNow)
                    .Where(e => e.ForumId == id)
                    .DefaultIfEmpty()
                select new SqlLookupRow<ForumId, Forum?>
                {
                    Key = id,
                    Exists = f != null,
                    Value = f
                })
            .ProjectToType<SqlLookupRow<ForumId, T>>()
            .ToResultDictionaryAsync(query.ForumIds.Count, static _ => ForumNotFoundError.Instance, cancellationToken);
    }

    public async Task<IReadOnlyList<T>> GetAllAsync<T>(GetForumsPagedQuery<T> query,
        CancellationToken cancellationToken)
    {
        var queryable = _dbContext.Forums
            .WhereCanRead(_dbContext, query.QueriedBy, DateTime.UtcNow);
        if (query.Title is { } title)
        {
            queryable = queryable.Where(e =>
                e.Title.Contains(title, StringComparison.OrdinalIgnoreCase));
        }

        var forums = await queryable
            .Where(e => query.CreatedBy == null || e.CreatedBy == query.CreatedBy)
            .ApplySort(query)
            .ApplyPagination(query)
            .ProjectToType<T>()
            .ToListAsyncLinqToDB(cancellationToken);

        return forums;
    }

    public async Task<Count> GetCountAsync(GetForumsCountQuery query, CancellationToken cancellationToken)
    {
        var queryable = _dbContext.Forums
            .WhereCanRead(_dbContext, query.QueriedBy, DateTime.UtcNow)
            .Where(e => query.CreatedBy == null || e.CreatedBy == query.CreatedBy);

        var count = await queryable.CountAsyncLinqToDB(cancellationToken);

        return Count.From(count);
    }

    public Task<Dictionary<ForumId, Result<Count, ForumNotFoundError>>> GetForumsCategoriesCountAsync(
        GetForumsCategoriesCountQuery query,
        CancellationToken cancellationToken)
    {
        var forums =
            from id in _dbContext.ToTvcLinqToDb(query.ForumIds)
            from f in _dbContext.Forums
                .WhereCanRead(_dbContext, query.QueriedBy, DateTime.UtcNow)
                .Where(e => e.ForumId == id)
                .DefaultIfEmpty()
            select new
            {
                ForumId = id,
                Exists = f != null
            };

        return (
                from f in forums
                from c in _dbContext.Categories
                    .WhereCanRead(_dbContext, query.QueriedBy, DateTime.UtcNow)
                    .Where(e => e.ForumId == f.ForumId)
                    .DefaultIfEmpty()
                group c by f
                into g
                select new SqlLookupRow<ForumId, Count>
                {
                    Key = g.Key.ForumId,
                    Exists = g.Key.Exists,
                    Value = Count.From(g.CountExt(e => e.CategoryId))
                })
            .ToResultDictionaryAsync(query.ForumIds.Count, static _ => ForumNotFoundError.Instance, cancellationToken);
    }
}
