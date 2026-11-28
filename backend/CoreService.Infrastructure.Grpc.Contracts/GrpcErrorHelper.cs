using CoreService.Domain.Errors;
using Grpc.Core;
using Shared.Domain.Abstractions.Errors;

namespace CoreService.Infrastructure.Grpc.Contracts;

public static class GrpcErrorHelper
{
    public static RpcException GetRpcException(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        var (statusCode, detail, errorType) = error switch
        {
            ThreadNotFoundError => (StatusCode.NotFound, "Thread not found", nameof(ThreadNotFoundError)),
            PostNotFoundError => (StatusCode.NotFound, "Post not found", nameof(PostNotFoundError)),
            NonThreadOwnerError => (StatusCode.PermissionDenied, "Non thread owner", nameof(NonThreadOwnerError)),
            PermissionDeniedError => (StatusCode.PermissionDenied, "Permission denied", nameof(PermissionDeniedError)),
            _ => throw new InvalidOperationException($"No gRPC status is defined for {error.Type}.")
        };

        var metadata = new Metadata
        {
            { "error-type", errorType }
        };
        return new RpcException(new Status(statusCode, detail), metadata);
    }
}
