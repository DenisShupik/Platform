using System.Linq.Expressions;
using LinqToDB;
using LinqToDB.DataProvider.PostgreSQL;
using LinqToDB.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Shared.Application.Enums;
using Shared.Application.Interfaces;
using Shared.Domain.Abstractions;
using Shared.Domain.Abstractions.Errors;
using Shared.Domain.Abstractions.Results;
using Shared.Domain.Interfaces;
using Shared.Infrastructure.Persistence;
using Shared.Infrastructure.Persistence.Abstractions;

namespace Shared.Infrastructure.Extensions;

public static class QueryableExtensions
{
    private sealed class ScalarResult<T>
    {
        public required T Value { get; init; }
    }

    public static IQueryable<SqlRow<T>> WithRowPresence<T>(this IQueryable<T> source) =>
        source.Select(value => new SqlRow<T> { Exists = true, Value = value });

    public static async Task<Dictionary<TKey, Result<TValue, TError>>> ToResultDictionaryAsync<TKey, TValue, TError>(
        this IQueryable<SqlLookupRow<TKey, TValue, TError>> source, int count, CancellationToken cancellationToken)
        where TKey : notnull
        where TValue : notnull
        where TError : Error, IStatelessError<TError>, new()
    {
        var results = new Dictionary<TKey, Result<TValue, TError>>(count);
        await source.ForEachAsyncLinqToDB(row =>
            results.Add(row.Key, row.Exists ? row.Value : IStatelessError<TError>.Instance), cancellationToken);
        return results;
    }

    public static async Task<Dictionary<TKey, Result<TValue, TError>>> ToResultDictionaryAsync<TKey, TValue, TError>(
        this IQueryable<SqlLookupRow<TKey, TValue, TError>> source, int count, Func<TKey, TError> missing,
        CancellationToken cancellationToken)
        where TKey : notnull
        where TValue : notnull
        where TError : Error
    {
        ArgumentNullException.ThrowIfNull(missing);
        var results = new Dictionary<TKey, Result<TValue, TError>>(count);
        await source.ForEachAsyncLinqToDB(row =>
            results.Add(row.Key, row.Exists ? row.Value : missing(row.Key)), cancellationToken);
        return results;
    }

    public static IQueryable<T> WithLockLinq2Db<T>(this IQueryable<T> queryable, LockMode lockMode) where T : notnull
    {
        return lockMode switch
        {
            LockMode.None => queryable,
            LockMode.ForShare => queryable.QueryHint(PostgreSQLHints.ForShare),
            LockMode.ForUpdate => queryable.QueryHint(PostgreSQLHints.ForUpdate),
            _ => throw new ArgumentOutOfRangeException(nameof(lockMode))
        };
    }

    public static IQueryable<TId> ToTvcLinqToDb<TId, TPrimitive>(
        this DbContext context,
        IdSet<TId, TPrimitive> values)
        where TId : struct, IId, IHasTryFrom<TId, TPrimitive>, IVogen<TId, TPrimitive>
        where TPrimitive : ISpanParsable<TPrimitive>
    {
        var primitiveValues = VogenValueObjectConversions.ToPrimitiveArray<TId, TPrimitive>(values);

        return context.Database
            .SqlQuery<ScalarResult<TPrimitive>>(
                $"SELECT value AS \"Value\" FROM UNNEST({primitiveValues}) AS source(value)")
            .Select(value => Sql.ConvertTo<TId>.From(value.Value));
    }

    public static IOrderedQueryable<T> ApplySort<T, TKey>(this IQueryable<T> source,
        Expression<Func<T, TKey>> keySelector, SortOrderType sortOrder, bool isFirst)
    {
        var ascending = sortOrder == SortOrderType.Ascending;
        if (isFirst)
        {
            return ascending
                ? source.OrderBy(keySelector)
                : source.OrderByDescending(keySelector);
        }

        var ordered = (IOrderedQueryable<T>)source;
        return ascending
            ? ordered.ThenBy(keySelector)
            : ordered.ThenByDescending(keySelector);
    }

    public static IQueryable<T> ApplyPagination<T>(this IQueryable<T> queryable, IHasPagination request)
    {
        if (request.Offset != 0) queryable = queryable.Skip(request.Offset.Value);
        return queryable.Take(request.Limit.Value);
    }

    [ExpressionMethod(nameof(UnnestImpl))]
    public static IQueryable<T> Unnest<T>(this IDataContext dataContext, EnumSet<T> enumSet) where T : struct, Enum
        => throw new ServerSideOnlyException(nameof(Unnest));

    static Expression<Func<IDataContext, EnumSet<T>, IQueryable<T>>> UnnestImpl<T>() where T : struct, Enum =>
        (dataContext, enumSet) => dataContext.FromSqlScalar<T>($"UNNEST({enumSet})");
}
