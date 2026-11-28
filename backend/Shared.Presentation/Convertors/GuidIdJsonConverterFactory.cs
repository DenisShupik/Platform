using System.Text.Json;
using System.Text.Json.Serialization;
using Shared.Domain.Interfaces;

namespace Shared.Presentation.Convertors;

internal sealed class GuidIdJsonConverterFactory : JsonConverterFactory
{
    internal static GuidIdJsonConverterFactory Instance { get; } = new();

    private static readonly JsonConverter<Guid> GuidConverter =
        (JsonConverter<Guid>)JsonSerializerOptions.Default.GetConverter(typeof(Guid));

    private GuidIdJsonConverterFactory()
    {
    }

    public override bool CanConvert(Type typeToConvert) =>
        typeToConvert.IsValueType &&
        typeof(IId).IsAssignableFrom(typeToConvert) &&
        typeToConvert.GetInterfaces().Any(candidate =>
        {
            if (!candidate.IsGenericType || candidate.GetGenericTypeDefinition() != typeof(IVogen<,>))
                return false;

            var typeArguments = candidate.GetGenericArguments();
            return typeArguments[0] == typeToConvert && typeArguments[1] == typeof(Guid);
        });

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
    {
        var vogenConverter = JsonSerializerOptions.Default.GetConverter(typeToConvert);
        var converterType = typeof(GuidIdJsonConverter<>).MakeGenericType(typeToConvert);
        return (JsonConverter)Activator.CreateInstance(converterType, vogenConverter)!;
    }

    private sealed class GuidIdJsonConverter<T>(JsonConverter<T> vogenConverter) : JsonConverter<T>
        where T : struct, IId, IVogen<T, Guid>
    {
        public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            vogenConverter.Read(ref reader, typeToConvert, options);

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
            vogenConverter.Write(writer, value, options);

        public override T ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert,
            JsonSerializerOptions options) =>
            vogenConverter.ReadAsPropertyName(ref reader, typeToConvert, options);

        public override void WriteAsPropertyName(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
            GuidConverter.WriteAsPropertyName(writer, value.Value, options);
    }
}
