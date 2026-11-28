#nullable enable
using System;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shared.Domain.Abstractions.Errors;

namespace Shared.Presentation.Convertors;

internal static class ResultJsonPropertyNames
{
    internal static readonly JsonEncodedText Value = JsonEncodedText.Encode("value");
    internal static readonly JsonEncodedText Error = JsonEncodedText.Encode("error");
    internal static readonly JsonEncodedText ErrorCase = JsonEncodedText.Encode("errorCase");
}

internal static class ResultJsonErrorName<TError> where TError : Error
{
    internal static readonly byte[] Utf8 = Encoding.UTF8.GetBytes(typeof(TError).Name);
}

internal static class ResultJsonErrorCase
{
    internal static void ValidateDiscriminators(ReadOnlySpan<Type> types)
    {
        for (var i = 0; i < types.Length; i++)
            for (var j = 0; j < i; j++)
                if (types[i].Name == types[j].Name)
                    throw new NotSupportedException($"Result JSON requires distinct error names. '{types[i].Name}' occurs twice.");
    }
}

internal abstract class ResultJsonConverterBase<TValue, TResult>(
    JsonSerializerOptions options, params ResultJsonErrorCase<TResult>[] cases) : JsonConverter<TResult>
    where TValue : notnull
    where TResult : struct
{
    private readonly JsonConverter<TValue> _valueConverter = (JsonConverter<TValue>)options.GetConverter(typeof(TValue));

    protected abstract TResult FromValue(TValue value);
    protected abstract void WriteContents(Utf8JsonWriter writer, TResult result, JsonSerializerOptions options);

    public sealed override void Write(Utf8JsonWriter writer, TResult result, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        WriteContents(writer, result, options);
        writer.WriteEndObject();
    }

    protected void WriteValue(Utf8JsonWriter writer, TValue value, JsonSerializerOptions options)
    {
        writer.WritePropertyName(ResultJsonPropertyNames.Value);
        _valueConverter.Write(writer, value, options);
    }

    protected void WriteError(Utf8JsonWriter writer, int caseIndex, Error error, JsonSerializerOptions options)
    {
        var declared = cases[caseIndex];
        var concrete = declared;
        if (declared.Type != error.GetType())
        {
            concrete = GetConcreteCase(error.GetType());
            writer.WriteString(ResultJsonPropertyNames.ErrorCase, declared.Type.Name);
        }

        writer.WritePropertyName(ResultJsonPropertyNames.Error);
        concrete.Write(writer, error, options);
    }

    private ResultJsonErrorCase<TResult> GetConcreteCase(Type type)
    {
        foreach (var candidate in cases)
            if (candidate.Type == type) return candidate;
        throw new JsonException($"Error type '{type}' is missing from the Result contract.");
    }

    public sealed override TResult Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject) throw new JsonException("Expected a Result object.");

        TResult? value = null;
        Error? error = null;
        ResultJsonErrorCase<TResult>? concrete = null;
        ResultJsonErrorCase<TResult>? declared = null;
        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        {
            if (reader.TokenType != JsonTokenType.PropertyName) throw new JsonException("Expected a Result property.");
            var isValue = reader.ValueTextEquals("value"u8);
            var isError = reader.ValueTextEquals("error"u8);
            var isCase = reader.ValueTextEquals("errorCase"u8);
            if (!reader.Read()) throw new JsonException("Unexpected end of Result JSON.");
            if ((isValue || isError) && (value.HasValue || error is not null))
                throw new JsonException("Result JSON must contain exactly one value or error.");

            if (isValue)
                value = FromValue(_valueConverter.Read(ref reader, typeof(TValue), options)!);
            else if (isError)
            {
                concrete = cases.Length == 1 && cases[0].Type.IsSealed ? cases[0] : GetConcreteCase(reader);
                error = concrete.Read(ref reader, options);
            }
            else if (isCase)
            {
                if (declared is not null) throw new JsonException("Duplicate Result errorCase.");
                declared = ReadCaseName(ref reader);
            }
            else reader.Skip();
        }

        if (reader.TokenType != JsonTokenType.EndObject) throw new JsonException("Unexpected end of Result JSON.");
        if (error is not null)
        {
            if (declared is not null && (declared == concrete || !declared.Type.IsInstanceOfType(error)))
                throw new JsonException("Result errorCase cannot contain the supplied error.");
            return (declared ?? concrete!).FromError(error);
        }

        if (declared is not null || !value.HasValue) throw new JsonException("Expected a Result value or error.");
        return value.Value;
    }

    private ResultJsonErrorCase<TResult> GetConcreteCase(Utf8JsonReader probe)
    {
        if (probe.TokenType != JsonTokenType.StartObject || !probe.Read() ||
            probe.TokenType != JsonTokenType.PropertyName || !probe.ValueTextEquals("$type"u8) || !probe.Read())
            throw new JsonException("The first Result error property must be '$type'.");
        return ReadCaseName(ref probe);
    }

    private ResultJsonErrorCase<TResult> ReadCaseName(ref Utf8JsonReader reader)
    {
        if (reader.TokenType == JsonTokenType.String)
            foreach (var candidate in cases)
                if (reader.ValueTextEquals(candidate.Utf8Name)) return candidate;
        throw new JsonException("Unknown Result error discriminator.");
    }
}

internal abstract class ResultJsonErrorCase<TResult>(Type type, byte[] utf8Name)
{
    internal Type Type { get; } = type;
    internal byte[] Utf8Name { get; } = utf8Name;
    internal abstract Error Read(ref Utf8JsonReader reader, JsonSerializerOptions options);
    internal abstract void Write(Utf8JsonWriter writer, Error error, JsonSerializerOptions options);
    internal abstract TResult FromError(Error error);
}

internal sealed class ResultJsonErrorCase<TResult, TError>(JsonSerializerOptions options, Func<TError, TResult> fromError)
    : ResultJsonErrorCase<TResult>(typeof(TError), ResultJsonErrorName<TError>.Utf8) where TError : Error
{
    private readonly JsonConverter<TError> _converter = (JsonConverter<TError>)options.GetConverter(typeof(TError));

    internal override Error Read(ref Utf8JsonReader reader, JsonSerializerOptions options) =>
        _converter.Read(ref reader, typeof(TError), options) ?? throw new JsonException("Result error cannot be null.");

    internal override void Write(Utf8JsonWriter writer, Error error, JsonSerializerOptions options) =>
        _converter.Write(writer, (TError)error, options);

    internal override TResult FromError(Error error) => fromError((TError)error);
}
