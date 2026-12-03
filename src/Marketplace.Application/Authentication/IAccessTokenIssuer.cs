using Marketplace.Domain.Users;

namespace Marketplace.Application.Authentication;

public sealed record AccessToken(string Value, DateTimeOffset ExpiresAt);

public interface IAccessTokenIssuer
{
    AccessToken Issue(MarketplaceUser user);
}
