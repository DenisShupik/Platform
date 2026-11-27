using ProtoBuf;
using ProtoBuf.Meta;
using ProtoBuf.Serializers;

namespace Shared.Infrastructure.Grpc;

public sealed class GuidIdSerializer<T> : ISerializer<T> where T : IVogen<T, Guid>
{
    // IDs use protobuf-net's bcl.Guid message format.
    private static readonly ISerializer<Guid> GuidSerializer =
        TypeModel.GetInbuiltSerializer<Guid>(CompatibilityLevel.Level200);

    SerializerFeatures ISerializer<T>.Features
        => SerializerFeatures.CategoryMessage | SerializerFeatures.WireTypeString;

    T ISerializer<T>.Read(ref ProtoReader.State state, T value) =>
        T.From(GuidSerializer.Read(ref state, default));

    void ISerializer<T>.Write(ref ProtoWriter.State state, T value) =>
        GuidSerializer.Write(ref state, value.Value);
}
