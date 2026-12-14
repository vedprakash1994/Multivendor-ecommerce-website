namespace Marketplace.Application.Common;

public enum ServiceError { None, Invalid, NotFound, Forbidden, Conflict, Unavailable }

/// <summary>
/// The outcome of a use case: either a value, or an expected failure with a message.
/// Expected failures (validation, not found, conflicts) are results, not exceptions;
/// the API maps them to HTTP status codes in one place.
/// </summary>
public sealed record ServiceResult<T>(T? Value, ServiceError Error, string? Message)
{
    public bool Succeeded => Error == ServiceError.None;
    public static ServiceResult<T> Ok(T value) => new(value, ServiceError.None, null);
    public static ServiceResult<T> Fail(ServiceError error, string message) => new(default, error, message);
}

public static class ExceptionMessages
{
    /// <summary>ArgumentException appends " (Parameter 'x')"; users should not see that.</summary>
    public static string Clean(ArgumentException exception) =>
        exception.ParamName is null ? exception.Message : exception.Message.Replace($" (Parameter '{exception.ParamName}')", string.Empty);
}
