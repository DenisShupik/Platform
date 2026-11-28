namespace Shared.Domain.Abstractions.Errors;

/// <summary>
/// Marks an immutable error whose instances carry no request-specific data.
/// </summary>
public interface IStatelessError<TError> where TError : Error, IStatelessError<TError>, new()
{
    static TError Instance { get; } = new();
}
