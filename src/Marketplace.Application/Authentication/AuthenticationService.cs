using Marketplace.Domain.Users;
using Marketplace.Application.Messaging;
using Marketplace.Contracts.Accounts;

namespace Marketplace.Application.Authentication;

public sealed record AuthenticatedUser(Guid UserId, string Email, string Role, AccessToken Token);

public sealed class AuthenticationService(
    IUserRepository users,
    IPasswordHasher passwordHasher,
    IAccessTokenIssuer tokenIssuer,
    IMessagePublisher messagePublisher)
{
    public async Task<AuthenticatedUser?> RegisterAsync(string email, string password, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password) || password.Length < 12)
            return null;

        var normalizedEmail = email.Trim();
        if (await users.FindByEmailAsync(normalizedEmail, cancellationToken) is not null)
            return null;

        var user = MarketplaceUser.Create(normalizedEmail);
        user.SetPasswordHash(passwordHasher.Hash(user, password));
        if (!await users.AddAsync(user, cancellationToken))
            return null;

        await messagePublisher.PublishAsync(new AccountRegistered(user.Id, user.Email, DateTimeOffset.UtcNow), cancellationToken);

        return CreateAuthenticatedUser(user);
    }

    public async Task<AuthenticatedUser?> LoginAsync(string email, string password, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
            return null;

        var user = await users.FindByEmailAsync(email.Trim(), cancellationToken);
        if (user is null || !passwordHasher.Verify(user, password))
            return null;

        return CreateAuthenticatedUser(user);
    }

    private AuthenticatedUser CreateAuthenticatedUser(MarketplaceUser user) =>
        new(user.Id, user.Email, user.Role, tokenIssuer.Issue(user));
}
