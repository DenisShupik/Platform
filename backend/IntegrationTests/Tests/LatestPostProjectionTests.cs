using CoreService.Application.Dtos;
using CoreService.Application.Interfaces;
using CoreService.Application.UseCases;
using CoreService.Domain.Errors;
using CoreService.Domain.Interfaces;
using CoreService.Domain.ValueObjects;
using Microsoft.Extensions.DependencyInjection;
using Shared.Application.Abstractions;
using Shared.Application.Enums;
using Shared.Application.ValueObjects;
using Shared.Domain.Abstractions;
using Shared.Domain.Abstractions.Errors;
using Shared.Domain.ValueObjects;

namespace IntegrationTests.Tests;

public sealed class LatestPostProjectionTests
{
    [ClassDataSource<CoreServiceTestsFixture<LatestPostProjectionTests>>(Shared = SharedType.PerClass)]
    public required CoreServiceTestsFixture<LatestPostProjectionTests> Fixture { get; init; }

    [Test]
    public async Task ForumAndCategoryLookups_PreserveMissingIdsForStructProjections(CancellationToken cancellationToken)
    {
        var moderator = Fixture.GetCoreServiceClient(Fixture.TestModeratorUsername);
        var forumId = await moderator.CreateForumAsync(TestRequests.CreateForum, cancellationToken);
        var categoryId = await moderator.CreateCategoryAsync(TestRequests.CreateCategory(forumId), cancellationToken);
        var missingForum = ForumId.From(Guid.NewGuid());
        var missingCategory = CategoryId.From(Guid.NewGuid());
        var actor = new ActorContext(Fixture.TestUserId);
        using var scope = Fixture.Services.CreateScope();
        var forums = scope.ServiceProvider.GetRequiredService<IForumReadRepository>();
        var categories = scope.ServiceProvider.GetRequiredService<ICategoryReadRepository>();

        var forum = await forums.GetOneAsync<CreationDate>(
            new() { ForumId = forumId, QueriedBy = actor }, cancellationToken);
        var absentForum = await forums.GetOneAsync<CreationDate>(
            new() { ForumId = missingForum, QueriedBy = actor }, cancellationToken);
        var forumBatch = await forums.GetBulkAsync<CreationDate>(
            new() { ForumIds = new([forumId, missingForum]), QueriedBy = actor }, cancellationToken);
        await Assert.That(forum.TryGetValue(out var forumDate)).IsTrue();
        await Assert.That(absentForum.IsFailure).IsTrue();
        await Assert.That(forumBatch[forumId].TryGetValue(out var bulkForumDate)).IsTrue();
        await Assert.That(bulkForumDate).IsEqualTo(forumDate);
        await Assert.That(forumBatch[missingForum].TryGetValueOrError(out _, out var forumError)).IsFalse();
        await Assert.That(ReferenceEquals(forumError, ForumNotFoundError.Instance)).IsTrue();

        var category = await categories.GetOneAsync<CreationDate>(
            new() { CategoryId = categoryId, QueriedBy = actor }, cancellationToken);
        var absentCategory = await categories.GetOneAsync<CreationDate>(
            new() { CategoryId = missingCategory, QueriedBy = actor }, cancellationToken);
        var categoryBatch = await categories.GetBulkAsync<CreationDate>(
            new() { CategoryIds = new([categoryId, missingCategory]), QueriedBy = actor }, cancellationToken);
        await Assert.That(category.TryGetValue(out var categoryDate)).IsTrue();
        await Assert.That(categoryBatch[categoryId].TryGetValue(out var bulkCategoryDate)).IsTrue();
        await Assert.That(bulkCategoryDate).IsEqualTo(categoryDate);
        await Assert.That(absentCategory.TryGetValueOrError(out _, out var missingError)).IsFalse();
        await Assert.That(missingError!.CategoryId).IsEqualTo(missingCategory);
        await Assert.That(categoryBatch[missingCategory].TryGetValueOrError(out _, out var bulkError)).IsFalse();
        await Assert.That(bulkError!.CategoryId).IsEqualTo(missingCategory);
    }

    public readonly record struct CreationDate(DateTime CreatedAt);
    public readonly record struct PostThread(ThreadId ThreadId) : IHasThreadId;

    [Test]
    public async Task LatestPostQueries_ProjectTheLatestPostDirectly(CancellationToken cancellationToken)
    {
        var moderatorClient = Fixture.GetCoreServiceClient(Fixture.TestModeratorUsername);
        var userClient = Fixture.GetCoreServiceClient(Fixture.TestUsername);
        var forumId = await moderatorClient.CreateForumAsync(TestRequests.CreateForum, cancellationToken);
        var categoryId = await moderatorClient.CreateCategoryAsync(
            TestRequests.CreateCategory(forumId),
            cancellationToken);
        var threadId = await userClient.CreateThreadAsync(
            TestRequests.CreateThread(categoryId),
            cancellationToken);
        var emptyThreadId = await userClient.CreateThreadAsync(
            TestRequests.CreateThread(categoryId, "Empty thread"),
            cancellationToken);
        await userClient.CreatePostAsync(threadId, TestRequests.CreatePost, cancellationToken);
        var latestPostId = await userClient.CreatePostAsync(threadId, TestRequests.CreatePost, cancellationToken);
        var inaccessibleThreadId = await moderatorClient.CreateThreadAsync(
            TestRequests.CreateThread(categoryId, "Another user's draft"),
            cancellationToken);
        await moderatorClient.CreatePostAsync(inaccessibleThreadId, TestRequests.CreatePost, cancellationToken);

        using var scope = Fixture.Services.CreateScope();
        var queriedBy = new ActorContext(Fixture.TestUserId);
        var categoryRepository = scope.ServiceProvider.GetRequiredService<ICategoryReadRepository>();
        var categoryPosts = await categoryRepository.GetCategoriesPostsLatestAsync<PostDto>(
            new GetCategoriesPostsLatestQuery<PostDto>
            {
                CategoryIds = new IdSet<CategoryId, Guid>([categoryId]),
                QueriedBy = queriedBy
            },
            cancellationToken);

        var threadRepository = scope.ServiceProvider.GetRequiredService<IThreadReadRepository>();
        var missingThreadId = ThreadId.From(Guid.NewGuid());
        var threadPosts = await threadRepository.GetThreadsPostsLatestAsync<PostDto>(
            new GetThreadsPostsLatestQuery<PostDto>
            {
                ThreadIds = new IdSet<ThreadId, Guid>(
                    [threadId, emptyThreadId, inaccessibleThreadId, missingThreadId]),
                QueriedBy = queriedBy
            },
            cancellationToken);

        await Assert.That(categoryPosts[categoryId].PostId).IsEqualTo(latestPostId);

        var structPosts = await threadRepository.GetThreadsPostsLatestAsync<PostThread>(
            new() { ThreadIds = new([threadId, emptyThreadId]), QueriedBy = queriedBy }, cancellationToken);
        await Assert.That(structPosts[threadId].TryGetValue(out var projectedPost)).IsTrue();
        await Assert.That(projectedPost.ThreadId).IsEqualTo(threadId);
        await Assert.That(structPosts[emptyThreadId].TryGetFailure(out var absentPost)).IsTrue();
        await Assert.That(absentPost.TryGet<PostNotFoundError>(out _)).IsTrue();

        await Assert.That(threadPosts[threadId].TryGetValue(out var latestThreadPost)).IsTrue();
        await Assert.That(latestThreadPost!.PostId).IsEqualTo(latestPostId);

        await Assert.That(threadPosts[emptyThreadId].TryGetFailure(out var emptyThreadError)).IsTrue();
        await Assert.That(emptyThreadError.TryGet<PostNotFoundError>(out _)).IsTrue();

        await Assert.That(threadPosts[missingThreadId].TryGetFailure(out var missingThreadError)).IsTrue();
        await Assert.That(missingThreadError.TryGet<ThreadNotFoundError>(out _)).IsTrue();

        await Assert.That(threadPosts[inaccessibleThreadId].TryGetFailure(out var inaccessibleThreadError)).IsTrue();
        await Assert.That(inaccessibleThreadError.TryGet<PermissionDeniedError>(out _)).IsTrue();
    }

    [Test]
    public async Task PagedQueries_CombineExistenceAndAccessWithDataRead(CancellationToken cancellationToken)
    {
        var moderatorClient = Fixture.GetCoreServiceClient(Fixture.TestModeratorUsername);
        var userClient = Fixture.GetCoreServiceClient(Fixture.TestUsername);
        var forumId = await moderatorClient.CreateForumAsync(TestRequests.CreateForum, cancellationToken);
        var categoryId = await moderatorClient.CreateCategoryAsync(
            TestRequests.CreateCategory(forumId),
            cancellationToken);
        var emptyCategoryId = await moderatorClient.CreateCategoryAsync(
            TestRequests.CreateCategory(forumId),
            cancellationToken);
        var threadId = await userClient.CreateThreadAsync(
            TestRequests.CreateThread(categoryId),
            cancellationToken);
        await userClient.CreatePostAsync(threadId, TestRequests.CreatePost, cancellationToken);
        await userClient.CreatePostAsync(threadId, TestRequests.CreatePost, cancellationToken);
        var inaccessibleThreadId = await moderatorClient.CreateThreadAsync(
            TestRequests.CreateThread(categoryId, "Another user's draft"),
            cancellationToken);
        await moderatorClient.CreatePostAsync(inaccessibleThreadId, TestRequests.CreatePost, cancellationToken);

        using var scope = Fixture.Services.CreateScope();
        var queriedBy = new ActorContext(Fixture.TestUserId);
        var postRepository = scope.ServiceProvider.GetRequiredService<IPostReadRepository>();

        var postsResult = await postRepository.GetThreadPostsAsync<PostDto>(
            CreatePostsQuery<PostDto>(threadId, queriedBy),
            cancellationToken);
        await Assert.That(postsResult.TryGetValue(out var posts)).IsTrue();
        await Assert.That(posts!).Count().IsEqualTo(2);

        var emptyPageResult = await postRepository.GetThreadPostsAsync<PostDto>(
            CreatePostsQuery<PostDto>(threadId, queriedBy, PaginationOffset.From(100)),
            cancellationToken);
        await Assert.That(emptyPageResult.TryGetValue(out var emptyPage)).IsTrue();
        await Assert.That(emptyPage!).IsEmpty();

        var emptyStructPage = await postRepository.GetThreadPostsAsync<CreationDate>(
            CreatePostsQuery<CreationDate>(threadId, queriedBy, PaginationOffset.From(100)),
            cancellationToken);
        await Assert.That(emptyStructPage.TryGetValue(out var structPosts)).IsTrue();
        await Assert.That(structPosts!).IsEmpty();

        var missingThreadResult = await postRepository.GetThreadPostsAsync<PostDto>(
            CreatePostsQuery<PostDto>(ThreadId.From(Guid.NewGuid()), queriedBy),
            cancellationToken);
        await Assert.That(missingThreadResult.TryGetFailure(out var missingThreadError)).IsTrue();
        await Assert.That(missingThreadError.TryGet<ThreadNotFoundError>(out _)).IsTrue();

        var inaccessibleThreadResult = await postRepository.GetThreadPostsAsync<PostDto>(
            CreatePostsQuery<PostDto>(inaccessibleThreadId, queriedBy),
            cancellationToken);
        await Assert.That(inaccessibleThreadResult.TryGetFailure(out var inaccessibleThreadError)).IsTrue();
        await Assert.That(inaccessibleThreadError.TryGet<PermissionDeniedError>(out _)).IsTrue();

        var categoryRepository = scope.ServiceProvider.GetRequiredService<ICategoryReadRepository>();
        var threadsResult = await categoryRepository.GetCategoryThreadsAsync<ThreadDto>(
            CreateThreadsQuery<ThreadDto>(categoryId, queriedBy),
            cancellationToken);
        await Assert.That(threadsResult.TryGetValue(out var threads)).IsTrue();
        await Assert.That(threads!.Select(e => e.ThreadId)).IsEquivalentTo([threadId]);

        var emptyCategoryResult = await categoryRepository.GetCategoryThreadsAsync<ThreadDto>(
            CreateThreadsQuery<ThreadDto>(emptyCategoryId, queriedBy),
            cancellationToken);
        await Assert.That(emptyCategoryResult.TryGetValue(out var emptyCategory)).IsTrue();
        await Assert.That(emptyCategory!).IsEmpty();

        var emptyStructCategory = await categoryRepository.GetCategoryThreadsAsync<CreationDate>(
            CreateThreadsQuery<CreationDate>(emptyCategoryId, queriedBy),
            cancellationToken);
        await Assert.That(emptyStructCategory.TryGetValue(out var structThreads)).IsTrue();
        await Assert.That(structThreads!).IsEmpty();

        var missingCategoryResult = await categoryRepository.GetCategoryThreadsAsync<ThreadDto>(
            CreateThreadsQuery<ThreadDto>(CategoryId.From(Guid.NewGuid()), queriedBy),
            cancellationToken);
        await Assert.That(missingCategoryResult.TryGetFailure(out var missingCategoryError)).IsTrue();
        await Assert.That(missingCategoryError.TryGet<CategoryNotFoundError>(out _)).IsTrue();
    }

    private static GetThreadPostsPagedQuery<T> CreatePostsQuery<T>(
        ThreadId threadId,
        ActorContext queriedBy,
        PaginationOffset? offset = null) =>
        new()
        {
            ThreadId = threadId,
            QueriedBy = queriedBy,
            Offset = offset ?? PaginationOffset.Default,
            Limit = PaginationLimit.From(100),
            Sort = new SortCriteria<GetThreadPostsPagedQuerySortType>
            {
                Field = GetThreadPostsPagedQuerySortType.Index,
                Order = SortOrderType.Ascending
            }
        };

    private static GetCategoryThreadsPagedQuery<T> CreateThreadsQuery<T>(
        CategoryId categoryId,
        ActorContext queriedBy) =>
        new()
        {
            CategoryId = categoryId,
            State = null,
            QueriedBy = queriedBy,
            Offset = PaginationOffset.Default,
            Limit = PaginationLimit.From(100),
            Sort = new SortCriteria<GetCategoryThreadsPagedQuerySortType>
            {
                Field = GetCategoryThreadsPagedQuerySortType.Activity,
                Order = SortOrderType.Descending
            }
        };
}
