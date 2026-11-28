using LinqToDB.EntityFrameworkCore;
using Mapster;
using Microsoft.EntityFrameworkCore;
using Shared.Domain.Abstractions;
using Shared.Domain.Abstractions.Errors;
using Shared.Domain.Abstractions.Results;
using Shared.Domain.Errors;
using Shared.Domain.Extensions;
using Shared.Domain.ValueObjects;
using Shared.Infrastructure.Extensions;
using Shared.Infrastructure.Generator;
using Shared.Infrastructure.Persistence.Abstractions;
using UserService.Application.Interfaces;
using UserService.Application.UseCases;
using UserService.Domain.Entities;

namespace UserService.Infrastructure.Persistence.Repositories;

[GenerateApplySort(typeof(GetUsersPagedQuery<>), typeof(User))]
internal static partial class UserReadRepositoryExtensions;

public sealed class UserReadRepository : IUserReadRepository
{
    private readonly ReadApplicationDbContext _dbContext;

    public UserReadRepository(ReadApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Result<T, UserNotFoundError>> GetOneAsync<T>(UserId userId,
        CancellationToken cancellationToken)
        where T : notnull
    {
        var row = await _dbContext.Users
            .Where(x => x.UserId == userId)
            .ProjectToType<T>()
            .WithRowPresence()
            .FirstOrDefaultAsyncEF(cancellationToken);

        return row.Exists ? row.Value : UserNotFoundError.Instance;
    }

    public Task<Dictionary<UserId, Result<T, UserNotFoundError>>> GetBulkAsync<T>(
        IdSet<UserId, Guid> userIds,
        CancellationToken cancellationToken)
        where T : notnull
    {
        return (
                from id in _dbContext.ToTvcLinqToDb(userIds)
                from p in _dbContext.Users
                    .Where(x => x.UserId == id)
                    .DefaultIfEmpty()
                select new SqlLookupRow<UserId, User?>
                {
                    Key = id,
                    Exists = p != null,
                    Value = p
                })
            .ProjectToType<SqlLookupRow<UserId, T>>()
            .ToResultDictionaryAsync(userIds.Count, static _ => UserNotFoundError.Instance, cancellationToken);
    }

    public async Task<IReadOnlyList<T>> GetAllAsync<T>(GetUsersPagedQuery<T> request,
        CancellationToken cancellationToken)
    {
        IQueryable<User> query = _dbContext.Users;

        if (request.Username is { } username)
        {
            query = query.Where(user => user.Username.Contains(
                username.Value,
                StringComparison.OrdinalIgnoreCase));
        }

        var projection = await query
            .ApplySort(request)
            .ApplyPagination(request)
            .ProjectToType<T>()
            .ToListAsyncLinqToDB(cancellationToken);

        return projection;
    }
}
