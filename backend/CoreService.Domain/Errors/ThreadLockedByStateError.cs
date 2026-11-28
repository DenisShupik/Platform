using Shared.Domain.Abstractions.Errors;
using ThreadState = CoreService.Domain.Enums.ThreadState;

namespace CoreService.Domain.Errors;

public sealed record ThreadLockedByStateError(ThreadState State) : ConflictError
{
    internal static ThreadLockedByStateError PendingApproval { get; } = new(ThreadState.PendingApproval);
}
