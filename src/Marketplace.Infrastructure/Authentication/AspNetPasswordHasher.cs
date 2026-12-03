using Marketplace.Application.Authentication;
using Marketplace.Domain.Users;
using Microsoft.AspNetCore.Identity;

namespace Marketplace.Infrastructure.Authentication;

public sealed class AspNetPasswordHasher : IPasswordHasher
{
    private readonly PasswordHasher<MarketplaceUser> _hasher = new();

    public string Hash(MarketplaceUser user, string password) => _hasher.HashPassword(user, password);

    public bool Verify(MarketplaceUser user, string password) =>
        _hasher.VerifyHashedPassword(user, user.PasswordHash, password) is
            PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded;
}
