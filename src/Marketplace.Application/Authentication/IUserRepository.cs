using Marketplace.Domain.Users;

namespace Marketplace.Application.Authentication;

public interface IUserRepository
{
    Task<MarketplaceUser?> FindByEmailAsync(string email, CancellationToken cancellationToken);
    Task<bool> AddAsync(MarketplaceUser user, CancellationToken cancellationToken);
    Task<IReadOnlyList<MarketplaceUser>> ListAsync(CancellationToken cancellationToken);
}
