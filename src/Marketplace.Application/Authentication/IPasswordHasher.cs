using Marketplace.Domain.Users;

namespace Marketplace.Application.Authentication;

public interface IPasswordHasher
{
    string Hash(MarketplaceUser user, string password);
    bool Verify(MarketplaceUser user, string password);
}
