using System.Runtime.CompilerServices;
using System.Text.Json;
using CoreService.Domain.Errors;
using CoreService.Domain.ValueObjects;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Shared.Domain.Abstractions.Errors;
using Shared.Domain.Abstractions.Results;
using Shared.Domain.Errors;
using Shared.Presentation.Convertors;
using Shared.Presentation.Extensions;
using Shared.Presentation.Transformers;

namespace IntegrationTests.Tests;

public sealed class ResultTests
{
    [Test]
    public async Task Result_ExposesValueWithoutAllocatingFailure()
    {
        Result<string, FirstError, SecondError> result = "value";

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(result.TryGetValue(out var value, out _)).IsTrue();
        await Assert.That(value).IsEqualTo("value");
        await Assert.That(result.TryGetFailure(out _)).IsFalse();
    }

    [Test]
    public async Task Result_ConstructorInfersTheDeclaredErrorType()
    {
        Result<LookupError, LookupError> result = new(error: new(42));

        await Assert.That(result.TryGetFailure(out var failure)).IsTrue();
        await Assert.That(failure.TryGet<LookupError>(out var error)).IsTrue();
        await Assert.That(error!.Id).IsEqualTo(42);
    }

    [Test]
    public async Task SingleErrorResults_ExposeTheActiveErrorDirectly()
    {
        var expectedError = new LookupError(42);
        Result<string, LookupError> success = "value";
        Result<string, LookupError> failure = expectedError;
        SuccessOr<LookupError> succeededCommand = SuccessOr.Success;
        SuccessOr<LookupError> failedCommand = expectedError;

        await Assert.That(success.TryGetValueOrError(out var value, out var successError)).IsTrue();
        await Assert.That(value).IsEqualTo("value");
        await Assert.That(successError).IsNull();

        await Assert.That(failure.TryGetValueOrError(out var missingValue, out var error)).IsFalse();
        await Assert.That(missingValue).IsNull();
        await Assert.That(ReferenceEquals(error, expectedError)).IsTrue();

        await Assert.That(succeededCommand.TryGetError(out var commandSuccessError)).IsFalse();
        await Assert.That(commandSuccessError).IsNull();
        await Assert.That(failedCommand.TryGetError(out var commandError)).IsTrue();
        await Assert.That(ReferenceEquals(commandError, expectedError)).IsTrue();
    }

    [Test]
    public async Task ToResult_ReturnsTheValueOrTheSharedError()
    {
        string? missingValue = null;
        var present = "value".ToResult(ForumNotFoundError.Instance);
        var missingForum = missingValue.ToResult(ForumNotFoundError.Instance);
        var missingUser = missingValue.ToResult(UserNotFoundError.Instance);

        await Assert.That(present.TryGetValue(out var value)).IsTrue();
        await Assert.That(value).IsEqualTo("value");
        await Assert.That(missingForum.TryGetValueOrError(out _, out var forumError)).IsFalse();
        await Assert.That(ReferenceEquals(forumError, ForumNotFoundError.Instance)).IsTrue();
        await Assert.That(missingUser.TryGetValueOrError(out _, out var userError)).IsFalse();
        await Assert.That(ReferenceEquals(userError, UserNotFoundError.Instance)).IsTrue();
    }

    [Test]
    public async Task ToResult_UnwrapsNullableStructsIncludingTheirDefaultValue()
    {
        static LookupError UnexpectedError(int id) => throw new InvalidOperationException($"Unexpected missing ID {id}.");
        int? zero = 0;
        int? absent = null;
        Result<int, LookupError> value = zero.ToResult(7, UnexpectedError);
        Result<int, LookupError> missing = absent.ToResult(7, static id => new LookupError(id));
        Result<int, ForumNotFoundError> shared = absent.ToResult(ForumNotFoundError.Instance);

        await Assert.That(value.TryGetValue(out var number)).IsTrue();
        await Assert.That(number).IsEqualTo(0);
        await Assert.That(missing.TryGetValueOrError(out _, out var error)).IsFalse();
        await Assert.That(error!.Id).IsEqualTo(7);
        await Assert.That(shared.TryGetValueOrError(out _, out var sharedError)).IsFalse();
        await Assert.That(ReferenceEquals(sharedError, ForumNotFoundError.Instance)).IsTrue();
    }

    [Test]
    public async Task ToResult_CreatesErrorFromStateOnlyWhenMissing()
    {
        var errorFactoryCalls = 0;
        LookupError CreateError(int id)
        {
            errorFactoryCalls++;
            return new LookupError(id);
        }

        var present = "value".ToResult(42, CreateError);
        await Assert.That(present.TryGetValue(out var value)).IsTrue();
        await Assert.That(value).IsEqualTo("value");
        await Assert.That(errorFactoryCalls).IsEqualTo(0);

        string? missingValue = null;
        var missing = missingValue.ToResult(42, CreateError);
        await Assert.That(missing.TryGetValueOrError(out _, out var error)).IsFalse();
        await Assert.That(error!.Id).IsEqualTo(42);
        await Assert.That(errorFactoryCalls).IsEqualTo(1);
    }

    [Test]
    public async Task ToResult_PropagatesProvidedError()
    {
        var error = new FirstError();
        string? missingValue = null;
        var result = missingValue.ToResult(error);

        await Assert.That(result.TryGetFailure(out var failure)).IsTrue();
        await Assert.That(failure.TryGet<FirstError>(out var actual)).IsTrue();
        await Assert.That(ReferenceEquals(actual, error)).IsTrue();
    }

    [Test]
    public async Task Result_GetValueOrThrow_PassesTheActiveErrorToTheFactory()
    {
        var expectedError = new SecondError();
        Result<string, FirstError, SecondError> success = "value";
        Result<string, FirstError, SecondError> failure = expectedError;

        var value = success.GetValueOrThrow(
            static _ => throw new InvalidOperationException("Unexpected error factory"));

        await Assert.That(value).IsEqualTo("value");
        Error? actualError = null;
        await Assert.That(() => failure.GetValueOrThrow(error =>
        {
            actualError = error;
            return new ArgumentException();
        })).Throws<ArgumentException>();
        await Assert.That(ReferenceEquals(actualError, expectedError)).IsTrue();
    }

    [Test]
    public async Task SuccessOr_ExposesTypedFailure()
    {
        SuccessOr<FirstError, SecondError> result = new SecondError();

        await Assert.That(result.IsFailure).IsTrue();
        await Assert.That(result.TryGetFailure(out var failure)).IsTrue();
        await Assert.That(failure.TryGet<FirstError>(out _)).IsFalse();
        await Assert.That(failure.TryGet<SecondError>(out var error)).IsTrue();
        await Assert.That(error).IsNotNull();
    }

    [Test]
    public async Task Failure_PropagatesIntoCompatibleSuccessOr()
    {
        SuccessOr<SecondError, ThirdError> inner = new ThirdError();
        _ = inner.TryGetFailure(out var failure);

        SuccessOr<FirstError, SecondError, ThirdError> outer = failure;

        await Assert.That(outer.TryGetFailure(out var outerFailure)).IsTrue();
        await Assert.That(outerFailure.TryGet<ThirdError>(out _)).IsTrue();
        await Assert.That(outer.Match(static () => 0, static _ => 1, static _ => 2, static _ => 3)).IsEqualTo(3);
    }

    [Test]
    public async Task DefaultFailure_CannotBePropagated()
    {
        var singleError = default(Failure<SecondError>);
        var multipleErrors = default(Failure<SecondError, ThirdError>);

        await Assert.That(() => (SuccessOr<FirstError, SecondError>)singleError).Throws<InvalidOperationException>();
        await Assert.That(() => (Result<string, FirstError, SecondError, ThirdError>)multipleErrors)
            .Throws<InvalidOperationException>();
    }

    [Test]
    public async Task DefaultUnion_IsRejectedInsteadOfLookingSuccessful()
    {
        var result = default(Result<string, FirstError>);
        var successOr = default(SuccessOr<FirstError>);

        await Assert.That(() => result.IsSuccess).Throws<InvalidOperationException>();
        await Assert.That(() => successOr.IsSuccess).Throws<InvalidOperationException>();
        await Assert.That(() => result.TryGetValueOrError(out _, out _)).Throws<InvalidOperationException>();
        await Assert.That(() => successOr.TryGetError(out _)).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task SingleErrorSuccessOr_UsesOneMachineWord()
    {
        await Assert.That(Unsafe.SizeOf<SuccessOr<FirstError>>()).IsEqualTo(IntPtr.Size);
        await Assert.That(Unsafe.SizeOf<Failure<FirstError>>()).IsEqualTo(IntPtr.Size);
        await Assert.That(Unsafe.SizeOf<Result<object, FirstError>>()).IsEqualTo(IntPtr.Size * 2);
    }

    [Test]
    public async Task ResultJsonConverterFactory_SupportsEveryGeneratedArity()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
            .ApplyApiContractOptions()
            .ApplyApiContractOptions();
        var factory = options.Converters.OfType<ResultJsonConverterFactory>().Single();

        var supportedTypes = new[]
        {
            typeof(Result<string, FirstError>),
            typeof(Result<string, FirstError, SecondError>),
            typeof(Result<string, FirstError, SecondError, ThirdError>),
            typeof(Result<string, FirstError, SecondError, ThirdError, FourthError>),
            typeof(Result<string, FirstError, SecondError, ThirdError, FourthError, FifthError>),
            typeof(Result<string, FirstError, SecondError, ThirdError, FourthError, FifthError, SixthError>),
            typeof(Result<string, FirstError, SecondError, ThirdError, FourthError, FifthError, SixthError,
                SeventhError>)
        };

        await Assert.That(supportedTypes.All(factory.CanConvert)).IsTrue();
    }

    [Test]
    public async Task GeneratedResultJsonConverter_RoundTripsValueAndFailures()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
            .ApplyApiContractOptions();
        Result<string, FirstError> valueResult = "value";
        Result<string, FirstError> singleFailureResult = new FirstError();
        Result<string, FirstError, SecondError, ThirdError, FourthError, FifthError, SixthError,
            SeventhError> failureResult = new SeventhError();

        var valueJson = JsonSerializer.Serialize(valueResult, options);
        var singleFailureJson = JsonSerializer.Serialize(singleFailureResult, options);
        var failureJson = JsonSerializer.Serialize(failureResult, options);
        var restoredValue = JsonSerializer.Deserialize<Result<string, FirstError>>(valueJson, options);
        var restoredSingleFailure = JsonSerializer.Deserialize<Result<string, FirstError>>(
            singleFailureJson,
            options);
        var restoredFailure = JsonSerializer.Deserialize<Result<string, FirstError, SecondError, ThirdError,
            FourthError, FifthError, SixthError, SeventhError>>(failureJson, options);

        await Assert.That(restoredValue.TryGetValue(out var value)).IsTrue();
        await Assert.That(value).IsEqualTo("value");
        await Assert.That(restoredSingleFailure.TryGetFailure(out var singleFailure)).IsTrue();
        await Assert.That(singleFailure.TryGet<FirstError>(out _)).IsTrue();
        await Assert.That(restoredFailure.TryGetFailure(out var failure)).IsTrue();
        await Assert.That(failure.TryGet<SeventhError>(out _)).IsTrue();
    }

    [Test]
    public async Task GeneratedResultJsonConverter_ReadsEscapedErrorDiscriminator()
    {
        const string json = """{"error":{"$type":"\u0053econdError"}}""";
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web).ApplyApiContractOptions();

        var result = JsonSerializer.Deserialize<Result<string, FirstError, SecondError>>(json, options);

        await Assert.That(result.TryGetFailure(out var failure)).IsTrue();
        await Assert.That(failure.TryGet<SecondError>(out _)).IsTrue();
    }

    [Test]
    public async Task ResultJson_RoundTripsThePayloadAndTheChosenErrorCase()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web).ApplyApiContractOptions();
        var detail = new DetailedError(37);
        Result<string, BaseError, DetailedError> direct = detail;
        Result<string, BaseError, DetailedError> widened = (BaseError)detail;
        Result<string, DetailedError, BaseError> reversed = detail;

        var directJson = JsonSerializer.Serialize(direct, options);
        var widenedJson = JsonSerializer.Serialize(widened, options);
        await Assert.That(directJson).IsEqualTo("""{"error":{"$type":"DetailedError","code":37}}""");
        await Assert.That(JsonSerializer.Serialize(reversed, options)).IsEqualTo(directJson);
        using var document = JsonDocument.Parse(widenedJson);
        await Assert.That(document.RootElement.GetProperty("errorCase").GetString()).IsEqualTo(nameof(BaseError));
        await Assert.That(document.RootElement.GetProperty("error").GetProperty("code").GetInt32()).IsEqualTo(37);

        var restoredDirect = JsonSerializer.Deserialize<Result<string, BaseError, DetailedError>>(directJson, options);
        var restoredBase = JsonSerializer.Deserialize<Result<string, BaseError, DetailedError>>(widenedJson, options);
        var reordered = JsonSerializer.Deserialize<Result<string, BaseError, DetailedError>>(
            """{"error":{"$type":"DetailedError","code":37},"errorCase":"BaseError"}""", options);
        await Assert.That(restoredDirect.Match(_ => -1, _ => -1, error => error.Code)).IsEqualTo(37);
        await Assert.That(restoredBase.Match(_ => -1, error => ((DetailedError)error).Code, _ => -1)).IsEqualTo(37);
        await Assert.That(reordered.Match(_ => -1, error => ((DetailedError)error).Code, _ => -1)).IsEqualTo(37);

        Result<string, BaseError> undeclared = detail;
        await Assert.That(() => JsonSerializer.Serialize(undeclared, options)).Throws<JsonException>();
        await Assert.That(() => JsonSerializer.Deserialize<Result<string, FirstError, SecondError>>(
            """{"errorCase":"FirstError","error":{"$type":"SecondError"}}""", options)).Throws<JsonException>();
    }

    [Test]
    public async Task ResultJson_RejectsAmbiguousDiscriminators()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web).ApplyApiContractOptions();
        Result<int, FirstError, Other.FirstError> result = 1;
        await Assert.That(() => JsonSerializer.Serialize(result, options)).Throws<NotSupportedException>();
    }

    [Test]
    public async Task ResultOpenApi_DescribesTheCaseOnlyForOverlappingErrors(CancellationToken cancellationToken)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.ApplyApiContractOptions());
        builder.Services.AddOpenApi(options =>
        {
            options.CreateSchemaReferenceId = _ => null;
            options.AddSchemaTransformer<ErrorSchemaTransformer>();
            options.AddSchemaTransformer<ResultSchemaTransformer>();
        });
        await using var app = builder.Build();
        app.MapOpenApi();
        app.MapGet("/overlap", () => (Result<string, BaseError, DetailedError>)"value");
        app.MapGet("/disjoint", () => (Result<string, FirstError, SecondError>)"value");
        await app.StartAsync(cancellationToken);
        using var client = app.GetTestClient();
        using var document = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json", cancellationToken));

        var paths = document.RootElement.GetProperty("paths");
        JsonElement FailureProperties(string path) => paths.GetProperty(path).GetProperty("get").GetProperty("responses")
            .GetProperty("200").GetProperty("content").GetProperty("application/json").GetProperty("schema")
            .GetProperty("oneOf")[1].GetProperty("properties");
        await Assert.That(FailureProperties("/overlap").GetProperty("errorCase").GetProperty("enum")
            .EnumerateArray().Select(item => item.GetString()!)).IsEquivalentTo([nameof(BaseError)]);
        await Assert.That(FailureProperties("/disjoint").TryGetProperty("errorCase", out _)).IsFalse();
    }

    [Test]
    public async Task ResultJsonDictionary_WritesCanonicalGuidAndReadsBracedGuid()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web).ApplyApiContractOptions();
        var threadId = ThreadId.From(Guid.CreateVersion7());
        var batch = new Dictionary<ThreadId, Result<int, FirstError>> { [threadId] = 42 };
        var expected = JsonSerializer.Serialize(
            new Dictionary<Guid, Result<int, FirstError>> { [threadId.Value] = 42 }, options);

        var json = JsonSerializer.Serialize(batch, options);
        var bracedKeyJson = json.Replace(threadId.Value.ToString("D"), threadId.Value.ToString("B"),
            StringComparison.Ordinal);
        var restored = JsonSerializer.Deserialize<Dictionary<ThreadId, Result<int, FirstError>>>(bracedKeyJson, options);

        await Assert.That(json).IsEqualTo(expected);
        await Assert.That(restored![threadId].TryGetValue(out var value)).IsTrue();
        await Assert.That(value).IsEqualTo(42);
    }

    private sealed record LookupError(int Id) : Error;
    private record BaseError : Error;
    private sealed record DetailedError(int Code) : BaseError;
    private sealed record FirstError : Error;
    private sealed record SecondError : Error;
    private sealed record ThirdError : Error;
    private sealed record FourthError : Error;
    private sealed record FifthError : Error;
    private sealed record SixthError : Error;
    private sealed record SeventhError : Error;

    private static class Other
    {
        public sealed record FirstError : Error;
    }
}
