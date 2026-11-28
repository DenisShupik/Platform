using Shared.Domain.Abstractions.Errors;

namespace Shared.Domain.Abstractions.Results;

public static class ResultExtensions
{
    extension<TValue>(TValue? value) where TValue : class
    {
        /// <summary>
        /// Uses the supplied error when the value is null.
        /// </summary>
        public Result<TValue, TError> ToResult<TError>(TError errorWhenNull)
            where TError : Error =>
            value is null ? errorWhenNull : value;

        /// <summary>
        /// Creates an error from the supplied state only when the value is null.
        /// </summary>
        public Result<TValue, TError> ToResult<TState, TError>(TState state, Func<TState, TError> createError)
            where TError : Error
        {
            ArgumentNullException.ThrowIfNull(createError);
            return value is null ? createError(state) : value;
        }
    }

    extension<TValue>(TValue? value) where TValue : struct
    {
        public Result<TValue, TError> ToResult<TError>(TError errorWhenNull) where TError : Error =>
            value is { } present ? present : errorWhenNull;

        public Result<TValue, TError> ToResult<TState, TError>(TState state, Func<TState, TError> createError)
            where TError : Error
        {
            ArgumentNullException.ThrowIfNull(createError);
            return value is { } present ? present : createError(state);
        }
    }
}
