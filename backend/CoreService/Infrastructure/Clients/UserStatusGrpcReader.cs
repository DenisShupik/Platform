using CoreService.Application.Interfaces;
using Grpc.Core;
using Shared.Domain.ValueObjects;
using UserService.Infrastructure.Grpc.Contracts;

namespace CoreService.Infrastructure.Clients;

public sealed class UserStatusGrpcReader(IGrpcUserService userService) : IUserStatusReader
{
    public ValueTask<bool> ExistsAsync(UserId userId, CancellationToken cancellationToken) =>
        CheckAsync(userId, requireEnabled: false, cancellationToken);

    public ValueTask<bool> IsActiveAsync(UserId userId, CancellationToken cancellationToken) =>
        CheckAsync(userId, requireEnabled: true, cancellationToken);

    private async ValueTask<bool> CheckAsync(
        UserId userId,
        bool requireEnabled,
        CancellationToken cancellationToken)
    {
        try
        {
            var user = await userService.GetUserAsync(
                new GetUserRequest { UserId = userId },
                cancellationToken);
            return user is not null && (!requireEnabled || user.Enabled);
        }
        catch (RpcException exception) when (exception.StatusCode == StatusCode.NotFound)
        {
            return false;
        }
    }
}
