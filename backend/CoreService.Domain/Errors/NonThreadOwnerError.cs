using Shared.Domain.Abstractions.Errors;

namespace CoreService.Domain.Errors;

public sealed record NonThreadOwnerError : ForbiddenError, IStatelessError<NonThreadOwnerError>;
