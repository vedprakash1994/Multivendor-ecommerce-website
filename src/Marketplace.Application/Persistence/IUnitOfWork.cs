namespace Marketplace.Application.Persistence;

/// <summary>
/// Saves every change made through repositories in one database transaction.
/// Approving a seller changes two rows (the application and the user's role);
/// saving them together means they can never get out of step.
/// </summary>
public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
