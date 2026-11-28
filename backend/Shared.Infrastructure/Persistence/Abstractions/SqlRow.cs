namespace Shared.Infrastructure.Persistence.Abstractions;

/// <summary>Preserves row presence when the projected value itself can be default.</summary>
public readonly struct SqlRow<T>
{
    public required bool Exists { get; init; }
    public required T Value { get; init; }
}

public readonly struct SqlLookupRow<TKey, TValue>
{
    public required TKey Key { get; init; }
    public required bool Exists { get; init; }
    public required TValue Value { get; init; }
}
