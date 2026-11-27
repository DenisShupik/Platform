using CoreService.Infrastructure.Grpc.Contracts;
using Shared.Domain.ValueObjects;

namespace CoreService.Presentation.Grpc;

public sealed partial class GrpcCoreService
{
    private static ActorContext? ResolveActor(RequestedByActor? requestedBy) =>
        requestedBy is null ? null : new ActorContext(requestedBy.UserId);
}
