namespace Shared.Infrastructure.Persistence.Abstractions;

public readonly struct SqlKeyValue<TKey, TValue>
{
    public required TKey Key { get; init; }
    public required TValue Value { get; init; }
}
