using CoreService.Domain.Enums;
using Shared.Domain.Abstractions.Errors;

namespace CoreService.Domain.Errors;

public sealed record AuthorizationScopeNotFoundError(AuthorizationScopeType ScopeType) : NotFoundError
{
    public static AuthorizationScopeNotFoundError Forum { get; } = new(AuthorizationScopeType.Forum);
    public static AuthorizationScopeNotFoundError Category { get; } = new(AuthorizationScopeType.Category);
    public static AuthorizationScopeNotFoundError Thread { get; } = new(AuthorizationScopeType.Thread);
}
