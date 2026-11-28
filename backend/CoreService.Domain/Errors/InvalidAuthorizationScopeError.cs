using Shared.Domain.Abstractions.Errors;

namespace CoreService.Domain.Errors;

public sealed record InvalidAuthorizationScopeError : ValidationError, IStatelessError<InvalidAuthorizationScopeError>;
