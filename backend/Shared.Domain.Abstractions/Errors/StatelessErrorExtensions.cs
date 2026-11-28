namespace Shared.Domain.Abstractions.Errors;

public static class StatelessErrorExtensions
{
    extension<TError>(TError) where TError : Error, IStatelessError<TError>, new()
    {
        public static TError Instance => IStatelessError<TError>.Instance;
    }
}
