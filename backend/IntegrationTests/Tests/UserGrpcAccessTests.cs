using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.Extensions.DependencyInjection;
using ProtoBuf.Grpc.Client;
using ProtoBuf.Grpc.Configuration;
using Shared.Domain.Abstractions;
using Shared.Domain.ValueObjects;
using Shared.Infrastructure.Services;
using UserService.Infrastructure.Grpc.Contracts;

namespace IntegrationTests.Tests;

public sealed class UserGrpcAccessTests
{
    [ClassDataSource<UserServiceTestsFixture<UserGrpcAccessTests>>(Shared = SharedType.PerClass)]
    public required UserServiceTestsFixture<UserGrpcAccessTests> Fixture { get; init; }

    [Test]
    public async Task NotificationService_CanCallOnlyBulkUserLookup(CancellationToken cancellationToken)
    {
        using var httpClient = Fixture.CreateDefaultClient(
            new ServiceTokenService.Handler(Fixture.InfrastructureFixture.ServiceTokenService));
        using var channel = GrpcChannel.ForAddress(httpClient.BaseAddress!, new GrpcChannelOptions
        {
            HttpClient = httpClient
        });
        var clientFactory = Fixture.Services.GetRequiredService<ClientFactory>();
        var client = channel.CreateGrpcService<IGrpcUserService>(clientFactory);

        var response = await client.GetUsersAsync(new GetUsersRequest
        {
            UserIds = new IdSet<UserId, Guid>([UserId.From(Guid.CreateVersion7())])
        }, cancellationToken);
        await Assert.That(response.Users).IsEmpty();

        var error = await Assert.That(async () => await client.GetUserAsync(
                new GetUserRequest { UserId = Fixture.TestUserId }, cancellationToken))
            .Throws<RpcException>();
        await Assert.That(error?.StatusCode).IsEqualTo(StatusCode.PermissionDenied);
    }
}
