using Shared.Domain.Abstractions.Errors;

namespace CoreService.Domain.Errors;

public sealed record InvalidForumSanctionValidityError : ValidationError, IStatelessError<InvalidForumSanctionValidityError>;
