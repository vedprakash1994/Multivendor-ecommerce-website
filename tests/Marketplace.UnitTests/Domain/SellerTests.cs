using Marketplace.Domain.Sellers;

namespace Marketplace.UnitTests.Domain;

/// <summary>The seller application state machine: Pending -> Approved | Rejected -> (resubmit) Pending.</summary>
public sealed class SellerTests
{
    private static readonly Guid User = Guid.NewGuid();
    private static readonly Guid Admin = Guid.NewGuid();

    [Fact]
    public void Apply_starts_as_pending()
    {
        var seller = Seller.Apply(User, "  Clay Studio  ", "Ceramics");

        Assert.Equal(SellerStatus.Pending, seller.Status);
        Assert.Equal("Clay Studio", seller.ShopName);
        Assert.Null(seller.ReviewedAt);
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("   ")]
    public void Apply_rejects_a_short_shop_name(string name) =>
        Assert.Throws<ArgumentException>(() => Seller.Apply(User, name, ""));

    [Fact]
    public void Approve_records_who_reviewed_it()
    {
        var seller = Seller.Apply(User, "Clay Studio", "");

        seller.Approve(Admin);

        Assert.Equal(SellerStatus.Approved, seller.Status);
        Assert.Equal(Admin, seller.ReviewedBy);
        Assert.NotNull(seller.ReviewedAt);
    }

    [Fact]
    public void An_application_cannot_be_reviewed_twice()
    {
        var seller = Seller.Apply(User, "Clay Studio", "");
        seller.Approve(Admin);

        Assert.Throws<InvalidOperationException>(() => seller.Approve(Admin));
        Assert.Throws<InvalidOperationException>(() => seller.Reject(Admin, "Too late"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Reject_requires_a_reason(string reason)
    {
        var seller = Seller.Apply(User, "Clay Studio", "");
        Assert.Throws<ArgumentException>(() => seller.Reject(Admin, reason));
        Assert.Equal(SellerStatus.Pending, seller.Status);
    }

    [Fact]
    public void Rejected_application_can_be_resubmitted_and_the_reason_is_cleared()
    {
        var seller = Seller.Apply(User, "Clay Studio", "");
        seller.Reject(Admin, "Please describe your products.");

        seller.Resubmit("Clay Studio", "Hand-thrown mugs and bowls.");

        Assert.Equal(SellerStatus.Pending, seller.Status);
        Assert.Null(seller.RejectionReason);
        Assert.Null(seller.ReviewedBy);
        Assert.Equal("Hand-thrown mugs and bowls.", seller.Description);
    }

    [Fact]
    public void Only_a_rejected_application_can_be_resubmitted()
    {
        var pending = Seller.Apply(User, "Clay Studio", "");
        Assert.Throws<InvalidOperationException>(() => pending.Resubmit("Clay Studio", ""));
    }
}
