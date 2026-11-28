using CoreService.Application.Interfaces;
using CoreService.Application.UseCases;
using CoreService.Domain.Entities;
using CoreService.Domain.Errors;
using CoreService.Domain.Interfaces;
using CoreService.Domain.ValueObjects;
using CoreService.Infrastructure.Persistence.Abstractions;
using CoreService.Infrastructure.Persistence.Extensions;
using LinqToDB;
using LinqToDB.EntityFrameworkCore;
using Mapster;
using Shared.Domain.Abstractions;
using Shared.Domain.Abstractions.Errors;
using Shared.Domain.Abstractions.Results;
using Shared.Domain.ValueObjects;
using Shared.Infrastructure.Extensions;
using Shared.Infrastructure.Generator;
using Shared.Infrastructure.Persistence.Abstractions;
using Thread = CoreService.Domain.Entities.Thread;

namespace CoreService.Infrastructure.Persistence.Repositories;

[GenerateApplySort(typeof(GetThreadsPagedQuery<>), typeof(Thread))]
internal static partial class ThreadReadRepositoryExtensions;

public sealed class ThreadReadRepository : IThreadReadRepository
{
    private readonly ReadApplicationDbContext _dbContext;

    public ThreadReadRepository(ReadApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Result<AuthorizationScope, ThreadNotFoundError>> GetAuthorizationScopeAsync(
        ThreadId threadId,
        CancellationToken cancellationToken)
    {
        var scope = await (
                from thread in _dbContext.Threads
                from category in _dbContext.Categories.Where(category => category.CategoryId == thread.CategoryId)
                where thread.ThreadId == threadId
                select new { category.ForumId, thread.CategoryId, thread.ThreadId })
            .FirstOrDefaultAsyncLinqToDB(cancellationToken);

        return scope is null
            ? ThreadNotFoundError.Instance
            : AuthorizationScope.Thread(scope.ForumId, scope.CategoryId, scope.ThreadId);
    }


    public async Task<Result<T, ThreadNotFoundError, PermissionDeniedError>> GetOneAsync<T>(
        GetThreadQuery<T> query,
        CancellationToken cancellationToken)
        where T : notnull
    {
        var result = await _dbContext.Threads
            .Where(e => e.ThreadId == query.ThreadId)
            .Select(e => new ProjectionWithAccess<Thread>
            {
                Projection = e,
                HasAccess = _dbContext.CanReadThread(e, query.QueriedBy, DateTime.UtcNow)
            })
            .ProjectToType<ProjectionWithAccess<T>>()
            .FirstOrDefaultAsyncLinqToDB(cancellationToken);

        return ToThreadResult(result);
    }


    public async Task<Dictionary<ThreadId, Result<T, ThreadNotFoundError, PermissionDeniedError>>> GetBulkAsync<T>(
        GetThreadsBulkQuery<T> query, CancellationToken cancellationToken) where T : notnull
    {
        var threads = new Dictionary<ThreadId, Result<T, ThreadNotFoundError, PermissionDeniedError>>(
            query.ThreadIds.Count);
        await (
                from id in _dbContext.ToTvcLinqToDb(query.ThreadIds)
                from t in _dbContext.Threads
                    .Where(e => e.ThreadId == id)
                    .DefaultIfEmpty()
                select new SqlKeyValue<ThreadId, ProjectionWithAccess<Thread>?>
                {
                    Key = id,
                    Value = t == null
                        ? null
                        : new ProjectionWithAccess<Thread>
                        {
                            Projection = t,
                            HasAccess = _dbContext.CanReadThread(t, query.QueriedBy, DateTime.UtcNow)
                        }
                })
            .ProjectToType<SqlKeyValue<ThreadId, ProjectionWithAccess<T>?>>()
            .ForEachAsyncLinqToDB(row => threads.Add(row.Key, ToThreadResult(row.Value)), cancellationToken);

        return threads;
    }

    public Task<List<T>> GetReadableAsync<T>(GetReadableThreadsQuery<T> query, CancellationToken cancellationToken)
        where T : notnull =>
        SelectReadableThreads(query.ThreadIds, query.QueriedBy)
            .ProjectToType<T>()
            .ToListAsyncLinqToDB(cancellationToken);

    public Task<List<ThreadId>> GetReadableIdsAsync(GetReadableThreadIdsQuery query, CancellationToken cancellationToken) =>
        SelectReadableThreads(query.ThreadIds, query.QueriedBy)
            .Select(thread => thread.ThreadId)
            .ToListAsyncLinqToDB(cancellationToken);

    private IQueryable<Thread> SelectReadableThreads(IdSet<ThreadId, Guid> threadIds, ActorContext? queriedBy)
    {
        var evaluatedAt = DateTime.UtcNow;
        return from id in _dbContext.ToTvcLinqToDb(threadIds)
               join thread in _dbContext.Threads on id equals thread.ThreadId
               where _dbContext.CanReadThread(thread, queriedBy, evaluatedAt)
               select thread;
    }

    public async Task<List<T>> GetAllAsync<T>(GetThreadsPagedQuery<T> query, CancellationToken cancellationToken)
    {
        var threads = await _dbContext.Threads
            .Where(e => _dbContext.CanReadThread(e, query.QueriedBy, DateTime.UtcNow))
            .ApplySort(query)
            .ApplyPagination(query)
            .ProjectToType<T>()
            .ToListAsyncLinqToDB(cancellationToken);
        return threads;
    }

    public async Task<Count> GetCountAsync(GetThreadsCountQuery query, CancellationToken cancellationToken)
    {
        var count = await _dbContext.Threads
            .Where(e => _dbContext.CanReadThread(e, query.QueriedBy, DateTime.UtcNow))
            .CountAsyncLinqToDB(cancellationToken);

        return Count.From(count);
    }

    public async Task<Dictionary<ThreadId, Result<Count, ThreadNotFoundError, PermissionDeniedError>>>
        GetThreadsPostsCountAsync(GetThreadsPostsCountQuery query,
            CancellationToken cancellationToken)
    {
        var availableThreads = (
                from id in _dbContext.ToTvcLinqToDb(query.ThreadIds)
                from t in _dbContext.Threads
                    .Where(e => e.ThreadId == id)
                    .DefaultIfEmpty()
                select new
                {
                    ThreadId = id,
                    CanRead = t != null ? _dbContext.CanReadThread(t, query.QueriedBy, DateTime.UtcNow) : (bool?)null,
                    PostCount = t != null ? t.PostCount : (Count?)null
                }
            )
            .AsCte();

        var counts = new Dictionary<ThreadId, Result<Count, ThreadNotFoundError, PermissionDeniedError>>(query.ThreadIds.Count);
        await availableThreads.ForEachAsyncLinqToDB(row => counts.Add(row.ThreadId, row.CanRead switch
        {
            null => ThreadNotFoundError.Instance,
            false => PermissionDeniedError.Instance,
            true => row.PostCount.GetValueOrDefault()
        }), cancellationToken);
        return counts;
    }

    public async Task<Dictionary<ThreadId, Result<T, ThreadNotFoundError, PermissionDeniedError, PostNotFoundError>>>
        GetThreadsPostsLatestAsync<T>(
            GetThreadsPostsLatestQuery<T> query,
            CancellationToken cancellationToken
        )
        where T : IHasThreadId
    {
        var availableThreads = (
                from id in _dbContext.ToTvcLinqToDb(query.ThreadIds)
                from t in _dbContext.Threads
                    .Where(e => e.ThreadId == id)
                    .DefaultIfEmpty()
                select new
                {
                    ThreadId = id,
                    CanRead = t != null ? _dbContext.CanReadThread(t, query.QueriedBy, DateTime.UtcNow) : (bool?)null
                }
            )
            .AsCte();

        var latestPosts = new Dictionary<ThreadId, Result<T, ThreadNotFoundError, PermissionDeniedError, PostNotFoundError>>(
            query.ThreadIds.Count);
        await (
                from at in availableThreads
                from p in _dbContext.Posts
                    .Where(e => e.ThreadId == at.ThreadId && at.CanRead != null && at.CanRead.Value)
                    .OrderByDescending(e => e.CreatedAt)
                    .ThenByDescending(e => e.PostId)
                    .Take(1)
                    .DefaultIfEmpty()
                select new SqlKeyValue<ThreadId, LatestPostRow<Post?>>
                {
                    Key = at.ThreadId,
                    Value = new LatestPostRow<Post?>
                    {
                        CanRead = at.CanRead,
                        HasPost = p != null,
                        Post = p
                    }
                })
            .ProjectToType<SqlKeyValue<ThreadId, LatestPostRow<T>>>()
            .ForEachAsyncLinqToDB(row => latestPosts.Add(row.Key, row.Value.CanRead switch
            {
                null => ThreadNotFoundError.Instance,
                false => PermissionDeniedError.Instance,
                true => row.Value.HasPost ? row.Value.Post : PostNotFoundError.Instance
            }), cancellationToken);

        return latestPosts;
    }

    private readonly struct LatestPostRow<T>
    {
        public required bool? CanRead { get; init; }
        public required bool HasPost { get; init; }
        public required T Post { get; init; }
    }

    private static Result<T, ThreadNotFoundError, PermissionDeniedError> ToThreadResult<T>(
        ProjectionWithAccess<T>? row)
        where T : notnull
    {
        if (row is null) return ThreadNotFoundError.Instance;
        if (!row.HasAccess) return PermissionDeniedError.Instance;

        return row.Projection;
    }
}
