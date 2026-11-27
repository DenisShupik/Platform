using CoreService.Domain.ValueObjects;
using CoreService.Infrastructure.Grpc.Contracts;
using Grpc.Net.Client;
using Microsoft.Extensions.DependencyInjection;
using ProtoBuf.Grpc.Client;
using ProtoBuf.Grpc.Configuration;
using Shared.Domain.Abstractions;
using Shared.Infrastructure.Services;

namespace IntegrationTests.Tests;

public sealed class CoreGrpcLookupTests
{
    [ClassDataSource<CoreServiceTestsFixture<CoreGrpcLookupTests>>(Shared = SharedType.PerClass)]
    public required CoreServiceTestsFixture<CoreGrpcLookupTests> Fixture { get; init; }

    [Test]
    public async Task ThreadAndPostLookups_ReturnProjectedValuesAndEmptyBulkResults(CancellationToken cancellationToken)
    {
        var moderator = Fixture.GetCoreServiceClient(Fixture.TestModeratorUsername);
        var forumId = await moderator.CreateForumAsync(TestRequests.CreateForum, cancellationToken);
        var categoryId = await moderator.CreateCategoryAsync(TestRequests.CreateCategory(forumId), cancellationToken);
        var createThread = TestRequests.CreateThread(categoryId);
        var threadId = await moderator.CreateThreadAsync(createThread, cancellationToken);
        var postId = await moderator.CreatePostAsync(threadId, TestRequests.CreatePost, cancellationToken);

        using var httpClient = Fixture.CreateDefaultClient(
            new ServiceTokenService.Handler(Fixture.InfrastructureFixture.ServiceTokenService));
        using var channel = GrpcChannel.ForAddress(httpClient.BaseAddress!, new GrpcChannelOptions
        {
            HttpClient = httpClient
        });
        var clientFactory = Fixture.Services.GetRequiredService<ClientFactory>();
        var client = channel.CreateGrpcService<IGrpcCoreService>(clientFactory);
        var requestedBy = new RequestedByActor { UserId = Fixture.TestModeratorUserId };

        var thread = await client.GetThreadAsync(new GetThreadRequest
        {
            ThreadId = threadId,
            RequestedBy = requestedBy
        }, cancellationToken);
        await Assert.That(thread.ThreadId).IsEqualTo(threadId);
        await Assert.That(thread.CreatedBy).IsEqualTo(Fixture.TestModeratorUserId);
        await Assert.That(thread.PostCount.Value).IsEqualTo(1);

        var post = await client.GetPostAsync(new GetPostRequest
        {
            PostId = postId,
            RequestedBy = requestedBy
        }, cancellationToken);
        await Assert.That(post.PostId).IsEqualTo(postId);
        await Assert.That(post.ThreadId).IsEqualTo(threadId);
        await Assert.That(post.Content).IsEqualTo(TestRequests.CreatePost.Content);

        var missingThreadId = ThreadId.From(Guid.CreateVersion7());
        var bulkRequest = new GetThreadsRequest
        {
            ThreadIds = new IdSet<ThreadId, Guid>([threadId, missingThreadId]),
            RequestedBy = requestedBy
        };
        var threads = await client.GetThreadsAsync(bulkRequest, cancellationToken);
        await Assert.That(threads.Threads).HasSingleItem();
        await Assert.That(threads.Threads[0].ThreadId).IsEqualTo(threadId);

        var ids = await client.GetReadableThreadIdsAsync(bulkRequest, cancellationToken);
        await Assert.That(ids.ThreadIds).HasSingleItem();
        await Assert.That(ids.ThreadIds[0]).IsEqualTo(threadId);

        var titles = await client.GetReadableThreadTitlesAsync(bulkRequest, cancellationToken);
        await Assert.That(titles.Threads).HasSingleItem();
        await Assert.That(titles.Threads[0].ThreadId).IsEqualTo(threadId);
        await Assert.That(titles.Threads[0].Title).IsEqualTo(createThread.Title);

        var deniedRequest = new GetThreadsRequest
        {
            ThreadIds = bulkRequest.ThreadIds,
            RequestedBy = new RequestedByActor { UserId = Fixture.TestUserId }
        };
        var deniedIds = await client.GetReadableThreadIdsAsync(deniedRequest, cancellationToken);
        await Assert.That(deniedIds.ThreadIds).IsEmpty();
        var deniedTitles = await client.GetReadableThreadTitlesAsync(deniedRequest, cancellationToken);
        await Assert.That(deniedTitles.Threads).IsEmpty();

        var empty = await client.GetThreadsAsync(new GetThreadsRequest
        {
            ThreadIds = new IdSet<ThreadId, Guid>([missingThreadId]),
            RequestedBy = requestedBy
        }, cancellationToken);
        await Assert.That(empty.Threads).IsEmpty();
    }
}
