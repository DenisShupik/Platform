using CoreService.Domain.Errors;
using CoreService.Domain.ValueObjects;
using Shared.Domain.Abstractions.Errors;
using Shared.Domain.Abstractions.Results;
using Shared.Domain.ValueObjects;
using ThreadState = CoreService.Domain.Enums.ThreadState;

namespace CoreService.Domain.Entities;

/// <summary>
/// Тема
/// </summary>
public sealed class Thread
{
    /// <summary>
    /// Идентификатор темы
    /// </summary>
    public ThreadId ThreadId { get; private set; }

    /// <summary>
    /// Идентификатор раздела
    /// </summary>
    public CategoryId CategoryId { get; private set; }

    /// <summary>
    /// Название темы
    /// </summary>
    public ThreadTitle Title { get; private set; }

    /// <summary>
    /// Идентификатор пользователя, создавшего тему
    /// </summary>
    public UserId CreatedBy { get; private set; }

    /// <summary>
    /// Дата и время создания темы
    /// </summary>
    public DateTime CreatedAt { get; private set; }

    /// <summary>
    /// Состояние темы
    /// </summary>
    public ThreadState State { get; private set; }

    /// <summary>
    /// Количество сообщений в теме
    /// </summary>
    public Count PostCount { get; private set; }

    /// <summary>
    /// Идентификатор последнего заголовочного поста в теме
    /// </summary>
    public PostId? LastHeaderPostId { get; private set; }

    internal Thread(CategoryId categoryId, ThreadTitle title, UserId createdBy, DateTime createdAt)
    {
        ThreadId = ThreadId.From(Guid.CreateVersion7());
        CategoryId = categoryId;
        Title = title;
        CreatedBy = createdBy;
        CreatedAt = createdAt;
        State = ThreadState.Draft;
        PostCount = Count.Default;
        LastHeaderPostId = null;
    }

    public SuccessOr<ThreadNotInStateError, ThreadMustContainPostsError> RequestApproval()
    {
        if (State != ThreadState.Draft) return ThreadNotInStateError.ExpectedDraft;
        if (PostCount < 1) return ThreadMustContainPostsError.Instance;
        State = ThreadState.PendingApproval;
        return SuccessOr.Success;
    }

    public SuccessOr<ThreadNotInStateError> ApproveThread()
    {
        if (State != ThreadState.PendingApproval) return ThreadNotInStateError.ExpectedPendingApproval;
        State = ThreadState.Approved;
        return SuccessOr.Success;
    }

    public SuccessOr<ThreadNotInStateError> RejectThread()
    {
        if (State != ThreadState.PendingApproval) return ThreadNotInStateError.ExpectedPendingApproval;
        State = ThreadState.Draft;
        return SuccessOr.Success;
    }

    public Result<Post, ThreadLockedByStateError, NonThreadOwnerError, PostLimitReachedError>
        AddPost(
            PostContent content,
            UserId createdBy,
            DateTime createdAt)
    {
        if (State == ThreadState.PendingApproval) return ThreadLockedByStateError.PendingApproval;

        var newCount = PostCount.Increment();

        if (State == ThreadState.Draft)
        {
            if (CreatedBy != createdBy) return NonThreadOwnerError.Instance;

            if (newCount > 5) return PostLimitReachedError.Instance;
        }

        var post = Post.Create(ThreadId, content, createdBy, createdAt);

        PostCount = newCount;
        if (State == ThreadState.Draft) LastHeaderPostId = post.PostId;

        return post;
    }

    public SuccessOr<ThreadLockedByStateError, NonPostAuthorError, ApprovedHeaderPostDeletionForbiddenError>
        DeletePost(Post post, UserId deletedBy, bool canDeleteAnyPost)
    {
        if (State == ThreadState.PendingApproval) return ThreadLockedByStateError.PendingApproval;
        if (State == ThreadState.Draft && post.CreatedBy != deletedBy)
            return new NonPostAuthorError(ThreadId, post.PostId);
        if (State == ThreadState.Approved && IsHeaderPost(post.PostId))
            return ApprovedHeaderPostDeletionForbiddenError.Instance;
        if (State == ThreadState.Approved && post.CreatedBy != deletedBy && !canDeleteAnyPost)
            return new NonPostAuthorError(ThreadId, post.PostId);

        PostCount = PostCount.Decrement();

        return SuccessOr.Success;
    }

    public SuccessOr<
        PostStaleError,
        ThreadLockedByStateError,
        NonPostAuthorError,
        InsufficientPermissionToEditHeaderPostError>
        UpdatePost(
            Post post,
            PostContent newContent,
            RowVersion expectedRowVersion,
            UserId updatedBy,
            DateTime updatedAt,
            bool canEditAnyPost)
    {
        var canBeUpdated = EnsurePostCanBeUpdated(post, updatedBy, canEditAnyPost);
        if (canBeUpdated.TryGetFailure(out var authorizationFailure)) return authorizationFailure;

        if (post.UpdateContent(newContent, expectedRowVersion, updatedBy, updatedAt)
            .TryGetError(out var postError)) return postError;

        return SuccessOr.Success;
    }

    private SuccessOr<ThreadLockedByStateError, NonPostAuthorError, InsufficientPermissionToEditHeaderPostError>
        EnsurePostCanBeUpdated(Post post, UserId updatedBy, bool canEditAnyPost)
    {
        if (State == ThreadState.PendingApproval) return ThreadLockedByStateError.PendingApproval;
        if (State == ThreadState.Draft && post.CreatedBy != updatedBy)
            return new NonPostAuthorError(ThreadId, post.PostId);
        if (State == ThreadState.Approved && IsHeaderPost(post.PostId) && !canEditAnyPost)
            return InsufficientPermissionToEditHeaderPostError.Instance;
        if (State == ThreadState.Approved && post.CreatedBy != updatedBy && !canEditAnyPost)
            return new NonPostAuthorError(ThreadId, post.PostId);

        return SuccessOr.Success;
    }

    private bool IsHeaderPost(PostId postId) => LastHeaderPostId is { } lastHeaderPostId && postId <= lastHeaderPostId;
}
