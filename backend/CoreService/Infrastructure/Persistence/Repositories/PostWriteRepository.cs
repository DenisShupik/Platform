using CoreService.Application.Interfaces;
using CoreService.Domain.Entities;
using CoreService.Domain.Errors;
using CoreService.Domain.ValueObjects;
using LinqToDB.EntityFrameworkCore;
using Shared.Domain.Abstractions.Errors;
using Shared.Domain.Abstractions.Results;

namespace CoreService.Infrastructure.Persistence.Repositories;

public sealed class PostWriteRepository : IPostWriteRepository
{
    private readonly WriteApplicationDbContext _dbContext;

    public PostWriteRepository(WriteApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Result<Post, PostNotFoundError>> GetOneAsync(PostId postId, CancellationToken cancellationToken)
    {
        var post = await _dbContext.Posts
            .Where(e => e.PostId == postId)
            .FirstOrDefaultAsyncEF(cancellationToken);

        return post.ToResult(PostNotFoundError.Instance);
    }

    public void Add(Post post, string searchText)
    {
        var entry = _dbContext.Posts.Add(post);
        entry.Property<string>(Constants.SearchTextPropertyName).CurrentValue = searchText;
    }

    public void SetSearchText(Post post, string searchText)
    {
        _dbContext.Entry(post).Property<string>(Constants.SearchTextPropertyName).CurrentValue = searchText;
    }

    public void Remove(Post post)
    {
        _dbContext.Posts.Remove(post);
    }
}
