using Shared.Domain.Abstractions.Errors;

namespace CoreService.Domain.Errors;

public sealed record InvalidCategoryModeratorValidityError : ValidationError, IStatelessError<InvalidCategoryModeratorValidityError>;
