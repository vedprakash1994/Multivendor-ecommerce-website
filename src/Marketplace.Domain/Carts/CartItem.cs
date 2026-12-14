namespace Marketplace.Domain.Carts;

/// <summary>
/// One product in a user's cart. The cart stores only product and quantity;
/// prices are always read from the product, so a stale or tampered price can never be paid.
/// </summary>
public sealed class CartItem
{
    public const int MaxQuantity = 20;

    private CartItem() { }
    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public Guid ProductId { get; private set; }
    public int Quantity { get; private set; }
    public DateTimeOffset AddedAt { get; private set; }

    public static CartItem Create(Guid userId, Guid productId, int quantity)
    {
        if (userId == Guid.Empty) throw new ArgumentException("A user is required.", nameof(userId));
        if (productId == Guid.Empty) throw new ArgumentException("A product is required.", nameof(productId));
        var item = new CartItem { Id = Guid.NewGuid(), UserId = userId, ProductId = productId, AddedAt = DateTimeOffset.UtcNow };
        item.SetQuantity(quantity);
        return item;
    }

    public void SetQuantity(int quantity)
    {
        if (quantity is < 1 or > MaxQuantity)
            throw new ArgumentOutOfRangeException(nameof(quantity), $"Quantity must be between 1 and {MaxQuantity}.");
        Quantity = quantity;
    }
}
