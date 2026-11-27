using CoreService.Domain.ValueObjects;
using ProtoBuf;
using Shared.Domain.ValueObjects;
using Shared.Infrastructure.Extensions;

namespace IntegrationTests.Tests;

public sealed class VogenGrpcSerializationTests
{
    [Test]
    public async Task GrpcModel_RegistersValueObjectsFromContractFields()
    {
        var model = ServiceCollectionExtensions.CreateGrpcRuntimeTypeModel();
        var message = new ValueObjectMessage
        {
            ForumId = ForumId.From(Guid.CreateVersion7()),
            Title = CategoryTitle.From("Тестовый раздел"),
            Version = RowVersion.From(7u)
        };

        using var payload = new MemoryStream();
        model.Serialize(payload, message);
        payload.Position = 0;
        var received = model.Deserialize<ValueObjectMessage>(payload);

        await Assert.That(received.ForumId).IsEqualTo(message.ForumId);
        await Assert.That(received.Title).IsEqualTo(message.Title);
        await Assert.That(received.Version).IsEqualTo(message.Version);
    }

    [ProtoContract]
    private sealed class ValueObjectMessage
    {
        [ProtoMember(1)] public required ForumId ForumId { get; init; }
        [ProtoMember(2)] public required CategoryTitle Title { get; init; }
        [ProtoMember(3)] public RowVersion? Version { get; init; }
    }
}
