using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Shared.Domain.Abstractions;
using Shared.Domain.Abstractions.Errors;
using Shared.Domain.Errors;
using Shared.Domain.ValueObjects;
using UserService.Application.Interfaces;
using UserService.Domain.Entities;
using UserService.Domain.ValueObjects;
using UserService.Infrastructure.Persistence;

namespace IntegrationTests.Tests;

public sealed class UserSearchTests
{
    [ClassDataSource<UserServiceTestsFixture<UserSearchTests>>(Shared = SharedType.PerClass)]
    public required UserServiceTestsFixture<UserSearchTests> Fixture { get; init; }

    [Test]
    public async Task Lookups_DistinguishMissingUsersFromDefaultStructProjections(CancellationToken cancellationToken)
    {
        var userId = UserId.From(Guid.CreateVersion7());
        var missingId = UserId.From(Guid.CreateVersion7());
        await using var scope = Fixture.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WriteApplicationDbContext>();
        db.Users.Add(new User(userId, Username.From("disableduser"), "disabled@app.com", false, DateTime.UtcNow));
        await db.SaveChangesAsync(cancellationToken);

        var repository = scope.ServiceProvider.GetRequiredService<IUserReadRepository>();
        var found = await repository.GetOneAsync<UserStatus>(userId, cancellationToken);
        var absent = await repository.GetOneAsync<UserStatus>(missingId, cancellationToken);
        var batch = await repository.GetBulkAsync<UserStatus>(new IdSet<UserId, Guid>([userId, missingId, userId]),
            cancellationToken);

        await Assert.That(found.TryGetValue(out var status)).IsTrue();
        await Assert.That(status).IsEqualTo(default(UserStatus));
        await Assert.That(absent.IsFailure).IsTrue();
        await Assert.That(batch).Count().IsEqualTo(2);
        await Assert.That(batch[userId].TryGetValue(out var bulkStatus)).IsTrue();
        await Assert.That(bulkStatus).IsEqualTo(status);
        await Assert.That(batch[missingId].TryGetValueOrError(out _, out var missingUser)).IsFalse();
        await Assert.That(ReferenceEquals(missingUser, UserNotFoundError.Instance)).IsTrue();
    }

    public readonly record struct UserStatus(bool Enabled);

    [Test]
    public async Task UsernameFilter_IsCaseInsensitiveAndServerSide(CancellationToken cancellationToken)
    {
        var userId = UserId.From(Guid.CreateVersion7());
        const string username = "searchneedleuser";

        await using (var scope = Fixture.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<WriteApplicationDbContext>();
            dbContext.Users.Add(new User(
                userId,
                Username.From(username),
                $"{username}@app.com",
                true,
                DateTime.UtcNow));
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        using var client = Fixture.CreateClient();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en");
        using var response = await client.GetAsync("api/users?username=NEEDLE", cancellationToken);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await using var content = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(content, cancellationToken: cancellationToken);
        var usernames = document.RootElement
            .EnumerateArray()
            .Select(user => user.GetProperty("username").GetString())
            .ToList();

        await Assert.That(usernames).Contains(username);
    }
}
