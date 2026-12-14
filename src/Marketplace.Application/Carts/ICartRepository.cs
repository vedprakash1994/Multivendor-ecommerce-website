using Marketplace.Domain.Carts;

namespace Marketplace.Application.Carts;

/// <summary>A cart line joined with the product's current price, stock and shop.</summary>
public sealed record CartLineView(
    Guid ProductId, string ProductName, Guid SellerId, string ShopName,
    decimal UnitPrice, int Quantity, int StockQuantity, bool Available)
{
    public decimal LineTotal => UnitPrice * Quantity;

    /// <summary>Why this line cannot be bought right now, or null when it can.</summary>
    public string? Problem =>
        !Available ? "No longer available." :
        StockQuantity == 0 ? "Sold out." :
        Quantity > StockQuantity ? $"Only {StockQuantity} left." : null;
}

public interface ICartRepository
{
    Task<IReadOnlyList<CartItem>> GetItemsAsync(Guid userId, CancellationToken cancellationToken);
    Task<CartItem?> FindAsync(Guid userId, Guid productId, CancellationToken cancellationToken);
    Task<IReadOnlyList<CartLineView>> GetLinesAsync(Guid userId, CancellationToken cancellationToken);
    void Add(CartItem item);
    void Remove(CartItem item);
}
