using CoreService.Application.Interfaces;
using CoreService.Domain.Enums;
using CoreService.Domain.Errors;
using CoreService.Domain.ValueObjects;
using Shared.Domain.Abstractions.Errors;
using Shared.Domain.Abstractions.Results;

namespace CoreService.Application.Authorization;

using ScopeResult = Result<AuthorizationScope, AuthorizationScopeNotFoundError, InvalidAuthorizationScopeError>;

public sealed class AuthorizationScopeResolver(
    IForumReadRepository forums,
    ICategoryReadRepository categories,
    IThreadReadRepository threads) : IAuthorizationScopeResolver
{
    public async Task<ScopeResult> ResolveAsync(
        AuthorizationScopeType scopeType,
        ForumId? forumId,
        CategoryId? categoryId,
        ThreadId? threadId,
        CancellationToken cancellationToken) =>
        (scopeType, forumId, categoryId, threadId) switch
        {
            (AuthorizationScopeType.Platform, null, null, null) => AuthorizationScope.Platform,
            (AuthorizationScopeType.Forum, { } id, null, null) => FromLookup(
                await forums.GetAuthorizationScopeAsync(id, cancellationToken), AuthorizationScopeNotFoundError.Forum),
            (AuthorizationScopeType.Category, null, { } id, null) => FromLookup(
                await categories.GetAuthorizationScopeAsync(id, cancellationToken), AuthorizationScopeNotFoundError.Category),
            (AuthorizationScopeType.Thread, null, null, { } id) => FromLookup(
                await threads.GetAuthorizationScopeAsync(id, cancellationToken), AuthorizationScopeNotFoundError.Thread),
            _ => InvalidAuthorizationScopeError.Instance
        };

    private static ScopeResult FromLookup<TError>(Result<AuthorizationScope, TError> lookup,
        AuthorizationScopeNotFoundError missing) where TError : NotFoundError =>
        lookup.TryGetValue(out var scope) ? scope : missing;
}
