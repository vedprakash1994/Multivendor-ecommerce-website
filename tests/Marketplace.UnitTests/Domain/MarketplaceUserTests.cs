using Marketplace.Domain.Users;

namespace Marketplace.UnitTests.Domain;

public sealed class MarketplaceUserTests
{
    [Fact]
    public void A_new_user_is_a_customer() =>
        Assert.Equal(Roles.Customer, MarketplaceUser.Create("a@example.com").Role);

    [Theory]
    [InlineData(Roles.Seller)]
    [InlineData(Roles.Admin)]
    public void ChangeRole_accepts_known_roles(string role)
    {
        var user = MarketplaceUser.Create("a@example.com");
        user.ChangeRole(role);
        Assert.Equal(role, user.Role);
    }

    [Theory]
    [InlineData("SuperAdmin")]
    [InlineData("admin")]   // role names are case-sensitive on purpose
    [InlineData("")]
    public void ChangeRole_rejects_unknown_roles(string role)
    {
        var user = MarketplaceUser.Create("a@example.com");
        Assert.Throws<ArgumentOutOfRangeException>(() => user.ChangeRole(role));
        Assert.Equal(Roles.Customer, user.Role);
    }
}
