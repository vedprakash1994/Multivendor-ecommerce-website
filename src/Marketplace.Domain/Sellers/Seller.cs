namespace Marketplace.Domain.Sellers;

public enum SellerStatus { Pending, Approved, Rejected }

/// <summary>
/// A shop on the marketplace. A customer applies to open a shop (Pending);
/// an admin approves it (the user becomes a Seller) or rejects it with a reason.
/// A rejected applicant can fix the details and resubmit.
/// </summary>
public sealed class Seller
{
    public const int ShopNameMinLength = 3;
    public const int ShopNameMaxLength = 100;
    public const int DescriptionMaxLength = 1000;
    public const int RejectionReasonMaxLength = 500;

    private Seller() { }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string ShopName { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public SellerStatus Status { get; private set; }
    public string? RejectionReason { get; private set; }
    public DateTimeOffset AppliedAt { get; private set; }
    public DateTimeOffset? ReviewedAt { get; private set; }
    public Guid? ReviewedBy { get; private set; }

    public static Seller Apply(Guid userId, string shopName, string description)
    {
        if (userId == Guid.Empty) throw new ArgumentException("A user is required.", nameof(userId));
        var seller = new Seller { Id = Guid.NewGuid(), UserId = userId };
        seller.SetDetails(shopName, description);
        seller.MarkPending();
        return seller;
    }

    /// <summary>Lets a rejected applicant send corrected details for review again.</summary>
    public void Resubmit(string shopName, string description)
    {
        if (Status != SellerStatus.Rejected)
            throw new InvalidOperationException("Only a rejected application can be resubmitted.");
        SetDetails(shopName, description);
        MarkPending();
    }

    public void Approve(Guid adminId)
    {
        EnsurePending();
        Status = SellerStatus.Approved;
        RejectionReason = null;
        MarkReviewed(adminId);
    }

    public void Reject(Guid adminId, string reason)
    {
        EnsurePending();
        if (string.IsNullOrWhiteSpace(reason)) throw new ArgumentException("A rejection reason is required.", nameof(reason));
        if (reason.Trim().Length > RejectionReasonMaxLength)
            throw new ArgumentException($"The rejection reason can be at most {RejectionReasonMaxLength} characters.", nameof(reason));
        Status = SellerStatus.Rejected;
        RejectionReason = reason.Trim();
        MarkReviewed(adminId);
    }

    private void SetDetails(string shopName, string description)
    {
        var name = shopName?.Trim() ?? string.Empty;
        if (name.Length is < ShopNameMinLength or > ShopNameMaxLength)
            throw new ArgumentException($"The shop name must be {ShopNameMinLength}-{ShopNameMaxLength} characters.", nameof(shopName));
        var text = description?.Trim() ?? string.Empty;
        if (text.Length > DescriptionMaxLength)
            throw new ArgumentException($"The description can be at most {DescriptionMaxLength} characters.", nameof(description));
        ShopName = name;
        Description = text;
    }

    private void MarkPending()
    {
        Status = SellerStatus.Pending;
        RejectionReason = null;
        AppliedAt = DateTimeOffset.UtcNow;
        ReviewedAt = null;
        ReviewedBy = null;
    }

    private void EnsurePending()
    {
        if (Status != SellerStatus.Pending)
            throw new InvalidOperationException($"Only a pending application can be reviewed; this one is {Status}.");
    }

    private void MarkReviewed(Guid adminId)
    {
        if (adminId == Guid.Empty) throw new ArgumentException("The reviewing admin is required.", nameof(adminId));
        ReviewedAt = DateTimeOffset.UtcNow;
        ReviewedBy = adminId;
    }
}
