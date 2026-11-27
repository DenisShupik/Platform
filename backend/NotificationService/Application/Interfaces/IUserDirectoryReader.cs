using Shared.Domain.ValueObjects;
using UserService.Domain.ValueObjects;

namespace NotificationService.Application.Interfaces;

public interface IUserDirectoryReader
{
    ValueTask<Dictionary<UserId, Username>> GetUsernamesAsync(
        ICollection<UserId> userIds,
        CancellationToken cancellationToken);
}
