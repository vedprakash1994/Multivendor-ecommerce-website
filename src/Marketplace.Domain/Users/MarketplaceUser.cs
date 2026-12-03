namespace Marketplace.Domain.Users;

public sealed class MarketplaceUser
{
    private MarketplaceUser() { }

    public Guid Id { get; private set; }
    public string Email { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public string Role { get; private set; } = "Customer";

    public static MarketplaceUser Create(string email)
    {
        if (string.IsNullOrWhiteSpace(email)) throw new ArgumentException("Email is required.", nameof(email));
        return new MarketplaceUser { Id = Guid.NewGuid(), Email = email.Trim(), Role = "Customer" };
    }

    public void SetPasswordHash(string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(passwordHash)) throw new ArgumentException("A password hash is required.", nameof(passwordHash));
        PasswordHash = passwordHash;
    }
}
