using System.Collections.Concurrent;
using Marketplace.Application.Authentication;
using Marketplace.Domain.Users;

namespace Marketplace.Infrastructure.Authentication;

public sealed class InMemoryUserRepository : IUserRepository
{
    private readonly ConcurrentDictionary<string, MarketplaceUser> _users = new(StringComparer.OrdinalIgnoreCase);

    public Task<MarketplaceUser?> FindByIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_users.Values.SingleOrDefault(user => user.Id == userId));
    }

    public Task<MarketplaceUser?> FindByEmailAsync(string email, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _users.TryGetValue(email, out var user);
        return Task.FromResult(user);
    }

    public Task<bool> AddAsync(MarketplaceUser user, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_users.TryAdd(user.Email, user));
    }

    public Task<IReadOnlyList<MarketplaceUser>> ListAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<MarketplaceUser>>(_users.Values.OrderBy(user => user.Email).ToArray());
    }
}
