using Shared.Domain.Abstractions.Errors;

namespace CoreService.Domain.Errors;

public record PermissionDeniedError : ForbiddenError, IStatelessError<PermissionDeniedError>;
