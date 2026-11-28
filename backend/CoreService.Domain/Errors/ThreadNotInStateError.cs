using Shared.Domain.Abstractions.Errors;
using ThreadState = CoreService.Domain.Enums.ThreadState;

namespace CoreService.Domain.Errors;

public sealed record ThreadNotInStateError(ThreadState State) : ConflictError
{
    internal static ThreadNotInStateError ExpectedDraft { get; } = new(ThreadState.Draft);
    internal static ThreadNotInStateError ExpectedPendingApproval { get; } = new(ThreadState.PendingApproval);
}
