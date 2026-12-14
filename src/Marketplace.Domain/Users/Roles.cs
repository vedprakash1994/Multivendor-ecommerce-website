namespace Marketplace.Domain.Users;

/// <summary>
/// The roles a marketplace user can hold. Stored as text in the Users.Role column
/// and issued as the "role" claim in the JWT.
/// </summary>
public static class Roles
{
    public const string Customer = "Customer";
    public const string Seller = "Seller";
    public const string Admin = "Admin";

    public static IReadOnlyCollection<string> All { get; } = [Customer, Seller, Admin];

    public static bool IsValid(string? role) => role is not null && All.Contains(role);
}
