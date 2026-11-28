using Shared.Domain.Abstractions.Errors;

namespace CoreService.Domain.Errors;

public sealed record InsufficientPermissionToEditHeaderPostError : ForbiddenError, IStatelessError<InsufficientPermissionToEditHeaderPostError>;
