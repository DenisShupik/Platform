using CoreService.Domain.ValueObjects;
using ProtoBuf;
using Shared.Domain.Abstractions;
using Shared.TypeGenerator.Attributes;
using Thread = CoreService.Domain.Entities.Thread;

namespace CoreService.Infrastructure.Grpc.Contracts;

[ProtoContract]
public sealed class GetThreadsRequest
{
    /// <summary>
    /// Идентификаторы тем
    /// </summary>
    [ProtoMember(1)]
    public required IdSet<ThreadId, Guid> ThreadIds { get; init; }

    /// <summary>
    /// Пользователь, от имени которого сервис запрашивает темы
    /// </summary>
    [ProtoMember(2)]
    public RequestedByActor? RequestedBy { get; init; }
}

[ProtoContract]
public sealed class GetThreadsResponse(List<GetThreadResponse> threads)
{
    public GetThreadsResponse() : this([])
    {
    }

    /// <summary>
    /// Темы
    /// </summary>
    [ProtoMember(1)]
    public List<GetThreadResponse> Threads { get; } = threads;
}

[ProtoContract]
public sealed class GetReadableThreadIdsResponse(List<ThreadId> threadIds)
{
    public GetReadableThreadIdsResponse() : this([])
    {
    }

    [ProtoMember(1)]
    public List<ThreadId> ThreadIds { get; } = threadIds;
}

[ProtoContract]
public sealed class GetReadableThreadTitlesResponse(List<ReadableThreadTitle> threads)
{
    public GetReadableThreadTitlesResponse() : this([])
    {
    }

    [ProtoMember(1)]
    public List<ReadableThreadTitle> Threads { get; } = threads;
}

[ProtoContract]
[ProtoPartialMember(1, nameof(ReadableThreadTitle.ThreadId))]
[ProtoPartialMember(2, nameof(ReadableThreadTitle.Title))]
[Include(typeof(Thread), PropertyGenerationMode.AsRequired, nameof(Thread.ThreadId), nameof(Thread.Title))]
public sealed partial class ReadableThreadTitle;
