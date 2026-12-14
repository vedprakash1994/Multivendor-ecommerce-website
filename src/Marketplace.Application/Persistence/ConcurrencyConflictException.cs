namespace Marketplace.Application.Persistence;

/// <summary>
/// Thrown by <see cref="IUnitOfWork.SaveChangesAsync"/> when another request changed
/// the same rows first (for example two customers buying the last item at once).
/// Nothing is saved; the use case decides what to tell the user.
/// </summary>
public sealed class ConcurrencyConflictException(string message, Exception? innerException = null)
    : Exception(message, innerException);
