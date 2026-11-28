using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using CoreService.Application.Authorization;
using CoreService.Application.Interfaces;
using CoreService.Application.UseCases;
using CoreService.Domain.Errors;
using CoreService.Domain.ValueObjects;
using CoreService.Presentation.Rest;
using CoreService.Presentation.Rest.Dtos;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Http.Json;
using Shared.Application.Enums;
using Shared.Application.ValueObjects;
using Shared.Domain.Abstractions.Errors;
using Shared.Domain.Abstractions.Results;
using Shared.Domain.ValueObjects;
using Shared.Presentation.Abstractions;
using Shared.Presentation.Extensions;
using Shared.Presentation.ValueObjects;

namespace IntegrationTests.Tests;

public sealed class StatelessErrorTests
{
    [Test]
    public async Task Search_ReusesTheCompletedTaskForInvalidPagination(CancellationToken cancellationToken)
    {
        var query = new SearchQuery
        {
            Term = SearchTerm.From("term"),
            Offset = PaginationOffset.From(1),
            Limit = PaginationLimit.From(10),
            Cursor = SearchCursor.From("cursor"),
            Sort = new() { Field = SearchQuerySortType.Relevance, Order = SortOrderType.Descending },
            Type = null,
            QueriedBy = null
        };
        var first = new SearchQueryHandler(null!).HandleAsync(query, cancellationToken);
        var second = new SearchQueryHandler(null!).HandleAsync(query, cancellationToken);

        await Assert.That(first.IsCompletedSuccessfully).IsTrue();
        await Assert.That(ReferenceEquals(first, second)).IsTrue();
        var result = await first;
        await Assert.That(result.Match(_ => false, _ => false,
            error => ReferenceEquals(error, InvalidSearchPaginationError.Instance))).IsTrue();
    }

    [Test]
    public async Task ResultJson_PreservesTheErrorCaseAndDerivedData()
    {
        var options = new JsonOptions().SerializerOptions.ApplyApiContractOptions();
        const string single = """{"error":{"$type":"ForumNotFoundError"}}""";
        var forum = JsonSerializer.Deserialize<Result<int, ForumNotFoundError>>(single, options);
        await Assert.That(forum.TryGetValueOrError(out _, out var missing)).IsFalse();
        await Assert.That(missing).IsTypeOf<ForumNotFoundError>();

        const string multi = """{"error":{"$type":"PermissionDeniedError"}}""";
        var permission = JsonSerializer.Deserialize<Result<int, PermissionDeniedError, DetailedDenial>>(multi, options);
        await Assert.That(permission.Match(_ => false, _ => true, _ => false)).IsTrue();

        Result<int, PermissionDeniedError, DetailedDenial> widened = (PermissionDeniedError)new DetailedDenial(37);
        var json = JsonSerializer.Serialize(widened, options);
        var restored = JsonSerializer.Deserialize<Result<int, PermissionDeniedError, DetailedDenial>>(json, options);
        await Assert.That(restored.Match(_ => -1, err => ((DetailedDenial)err).Code, _ => -1)).IsEqualTo(37);
    }

    [Test]
    public async Task ResultJson_PreservesCustomFactoriesAndReaderValidation()
    {
        var supplied = new ForumNotFoundError();
        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(info =>
        {
            if (info.Type == typeof(ForumNotFoundError)) info.CreateObject = () => supplied;
        });
        var custom = new JsonSerializerOptions(JsonSerializerDefaults.Web) { TypeInfoResolver = resolver }
            .ApplyApiContractOptions();
        const string json = """{"error":{"$type":"ForumNotFoundError"}}""";
        var result = JsonSerializer.Deserialize<Result<int, ForumNotFoundError>>(json, custom);
        await Assert.That(result.TryGetValueOrError(out _, out var missing)).IsFalse();
        await Assert.That(ReferenceEquals(missing, supplied)).IsTrue();

        var strict = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
        }.ApplyApiContractOptions();
        await Assert.That(() => JsonSerializer.Deserialize<Result<int, ForumNotFoundError>>(
            """{"error":{"$type":"ForumNotFoundError","unexpected":true}}""", strict)).Throws<JsonException>();
    }

    [Test]
    public async Task ErrorJson_HonorsExplicitObjectReferences()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { ReferenceHandler = ReferenceHandler.Preserve }
            .ApplyApiContractOptions();
        const string json = """{"$id":"1","$values":[{"$id":"2"},{"$id":"3"},{"$ref":"2"}]}""";
        var errors = JsonSerializer.Deserialize<List<ForumNotFoundError>>(json, options)!;
        await Assert.That(ReferenceEquals(errors[0], errors[1])).IsFalse();
        await Assert.That(ReferenceEquals(errors[0], errors[2])).IsTrue();
    }

    [Test]
    public async Task GeneratedEndpoint_ReusesOnlyTheCanonicalHttpResponse(CancellationToken cancellationToken)
    {
        var request = new CreateForumRequest
        {
            Body = new() { Title = ForumTitle.From("Forum") },
            RequestedBy = new ActorContext(UserId.From(Guid.CreateVersion7()))
        };
        var handler = new CreateForumCommandHandler(null!, new DeniedPolicy(PermissionDeniedError.Instance), null!);
        var first = await Api.CreateForumAsync(request, handler, cancellationToken);
        var second = await Api.CreateForumAsync(request, handler, cancellationToken);
        await Assert.That(ReferenceEquals(first, second)).IsTrue();
        await Assert.That(ReferenceEquals(((Forbid<PermissionDeniedError>)first.Result).Value,
            PermissionDeniedError.Instance)).IsTrue();

        foreach (var supplied in new PermissionDeniedError[] { new(), new DetailedDenial(37) })
        {
            var suppliedHandler = new CreateForumCommandHandler(null!, new DeniedPolicy(supplied), null!);
            var actual = await Api.CreateForumAsync(request, suppliedHandler, cancellationToken);
            await Assert.That(ReferenceEquals(((Forbid<PermissionDeniedError>)actual.Result).Value, supplied)).IsTrue();
        }
    }

    [Test]
    public async Task Search_ReusesThePaginationErrorResponse(CancellationToken cancellationToken)
    {
        var request = new SearchRequest
        {
            Term = SearchTerm.From("term"),
            Offset = PaginationOffset.From(1),
            Limit = PaginationLimitMin10Max100.From(10),
            Cursor = SearchCursor.From("cursor"),
            Sort = new() { Field = SearchQuerySortType.Relevance, Order = SortOrderType.Descending },
            Type = null,
            RequestedBy = null
        };
        var handler = new SearchQueryHandler(null!);
        var first = await Api.SearchAsync(request, handler, cancellationToken);
        var second = await Api.SearchAsync(request, handler, cancellationToken);
        await Assert.That(ReferenceEquals(first, second)).IsTrue();
        await Assert.That(ReferenceEquals(((BadRequest<InvalidSearchPaginationError>)first.Result).Value,
            InvalidSearchPaginationError.Instance)).IsTrue();
    }

    private sealed record DetailedDenial(int Code) : PermissionDeniedError;

    private sealed class DeniedPolicy(PermissionDeniedError error) : IForumPolicyEvaluator
    {
        public Task<IReadOnlySet<ForumPolicy>> GetAllowedAsync(ActorContext actor, AuthorizationScope scope,
            DateTime evaluatedAt, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<SuccessOr<PermissionDeniedError>> AuthorizeAsync(ActorContext actor, ForumPolicy policy,
            AuthorizationScope scope, DateTime evaluatedAt, CancellationToken cancellationToken) =>
            Task.FromResult<SuccessOr<PermissionDeniedError>>(error);
    }
}
