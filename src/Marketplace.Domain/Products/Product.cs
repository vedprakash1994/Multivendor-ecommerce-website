namespace Marketplace.Domain.Products;

/// <summary>
/// A product listed by one seller (shop). Only that seller may change it;
/// the ownership check happens in the application layer by always loading
/// products together with the signed-in seller's id.
/// </summary>
public sealed class Product
{
    public const int NameMinLength = 2;
    public const int NameMaxLength = 200;
    public const int DescriptionMaxLength = 2000;
    public const decimal MaxPrice = 1_000_000m;
    public const int MaxStock = 100_000;

    private Product() { }
    public Guid Id { get; private set; }
    public Guid SellerId { get; private set; }
    public Guid CategoryId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public decimal Price { get; private set; }
    public int StockQuantity { get; private set; }
    public bool IsActive { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>
    /// Concurrency token (SQL Server rowversion). If two requests change the same
    /// product at once, the second save fails instead of silently overwriting.
    /// Checkout will rely on this to avoid overselling stock.
    /// </summary>
    public byte[] RowVersion { get; private set; } = [];

    public static Product Create(Guid sellerId, Guid categoryId, string name, string description, decimal price, int stockQuantity)
    {
        if (sellerId == Guid.Empty) throw new ArgumentException("A seller is required.", nameof(sellerId));
        var product = new Product { Id = Guid.NewGuid(), SellerId = sellerId, IsActive = true, CreatedAt = DateTimeOffset.UtcNow };
        product.UpdateDetails(categoryId, name, description, price, stockQuantity);
        return product;
    }

    public void UpdateDetails(Guid categoryId, string name, string description, decimal price, int stockQuantity)
    {
        if (categoryId == Guid.Empty) throw new ArgumentException("A category is required.", nameof(categoryId));
        var trimmedName = name?.Trim() ?? string.Empty;
        if (trimmedName.Length is < NameMinLength or > NameMaxLength)
            throw new ArgumentException($"The product name must be {NameMinLength}-{NameMaxLength} characters.", nameof(name));
        var trimmedDescription = description?.Trim() ?? string.Empty;
        if (trimmedDescription.Length > DescriptionMaxLength)
            throw new ArgumentException($"The description can be at most {DescriptionMaxLength} characters.", nameof(description));
        ValidatePrice(price);
        if (stockQuantity is < 0 or > MaxStock)
            throw new ArgumentOutOfRangeException(nameof(stockQuantity), $"Stock must be between 0 and {MaxStock}.");

        CategoryId = categoryId;
        Name = trimmedName;
        Description = trimmedDescription;
        Price = price;
        StockQuantity = stockQuantity;
    }

    public void ChangePrice(decimal price)
    {
        ValidatePrice(price);
        Price = price;
    }

    public void AdjustStock(int quantityChange)
    {
        if (StockQuantity + quantityChange < 0) throw new InvalidOperationException("There is not enough stock.");
        if (StockQuantity + quantityChange > MaxStock) throw new InvalidOperationException($"Stock cannot exceed {MaxStock}.");
        StockQuantity += quantityChange;
    }

    public void Activate() => IsActive = true;
    public void Deactivate() => IsActive = false;

    private static void ValidatePrice(decimal price)
    {
        if (price <= 0 || price > MaxPrice)
            throw new ArgumentOutOfRangeException(nameof(price), $"Price must be greater than 0 and at most {MaxPrice:N0}.");
        if (decimal.Round(price, 2) != price)
            throw new ArgumentOutOfRangeException(nameof(price), "Price can have at most 2 decimal places.");
    }
}
