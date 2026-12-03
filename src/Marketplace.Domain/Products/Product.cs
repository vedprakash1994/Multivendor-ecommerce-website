namespace Marketplace.Domain.Products;

public sealed class Product
{
    private Product() { }
    public Guid Id { get; private set; }
    public Guid SellerId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public decimal Price { get; private set; }
    public int StockQuantity { get; private set; }
    public bool IsActive { get; private set; }

    public static Product Create(Guid sellerId, string name, decimal price, int stockQuantity)
    {
        if (sellerId == Guid.Empty) throw new ArgumentException("A seller is required.", nameof(sellerId));
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A product name is required.", nameof(name));
        if (price <= 0) throw new ArgumentOutOfRangeException(nameof(price));
        if (stockQuantity < 0) throw new ArgumentOutOfRangeException(nameof(stockQuantity));
        return new Product { Id = Guid.NewGuid(), SellerId = sellerId, Name = name.Trim(), Price = price, StockQuantity = stockQuantity, IsActive = true };
    }

    public void ChangePrice(decimal price)
    {
        if (price <= 0) throw new ArgumentOutOfRangeException(nameof(price));
        Price = price;
    }

    public void AdjustStock(int quantityChange)
    {
        if (StockQuantity + quantityChange < 0) throw new InvalidOperationException("There is not enough stock.");
        StockQuantity += quantityChange;
    }

    public void Deactivate() => IsActive = false;
}
