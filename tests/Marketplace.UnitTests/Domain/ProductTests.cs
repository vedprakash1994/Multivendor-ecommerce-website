using Marketplace.Domain.Products;

namespace Marketplace.UnitTests.Domain;

/// <summary>Business rules of a product. No database, no web server: these run in milliseconds.</summary>
public sealed class ProductTests
{
    private static readonly Guid Seller = Guid.NewGuid();
    private static readonly Guid Category = Guid.NewGuid();

    private static Product ValidProduct() => Product.Create(Seller, Category, "Stoneware mug", "Hand-thrown.", 18.50m, 10);

    [Fact]
    public void Create_with_valid_values_sets_every_field_and_is_active()
    {
        var product = Product.Create(Seller, Category, "  Stoneware mug  ", "  Hand-thrown.  ", 18.50m, 10);

        Assert.NotEqual(Guid.Empty, product.Id);
        Assert.Equal(Seller, product.SellerId);
        Assert.Equal(Category, product.CategoryId);
        Assert.Equal("Stoneware mug", product.Name);          // trimmed
        Assert.Equal("Hand-thrown.", product.Description);    // trimmed
        Assert.Equal(18.50m, product.Price);
        Assert.Equal(10, product.StockQuantity);
        Assert.True(product.IsActive);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("A")]
    public void Create_rejects_a_name_that_is_too_short(string name) =>
        Assert.Throws<ArgumentException>(() => Product.Create(Seller, Category, name, "", 10m, 1));

    [Fact]
    public void Create_rejects_a_name_that_is_too_long() =>
        Assert.Throws<ArgumentException>(() => Product.Create(Seller, Category, new string('x', Product.NameMaxLength + 1), "", 10m, 1));

    // Attributes cannot hold decimals: [InlineData(0.01)] would pass the double 0.01000000000000000020816...,
    // which the domain rightly rejects. TheoryData<decimal> keeps exact decimal values.
    public static TheoryData<decimal> InvalidPrices => new() { 0m, -1m, 1_000_000.01m, 1.999m };
    public static TheoryData<decimal> PricesAtTheLimits => new() { 0.01m, 18.5m, 1_000_000m };

    [Theory]
    [MemberData(nameof(InvalidPrices))]
    public void Create_rejects_an_invalid_price(decimal price) =>
        Assert.ThrowsAny<ArgumentException>(() => Product.Create(Seller, Category, "Mug", "", price, 1));

    [Theory]
    [MemberData(nameof(PricesAtTheLimits))]
    public void Create_accepts_prices_at_the_limits(decimal price) =>
        Assert.Equal(price, Product.Create(Seller, Category, "Mug", "", price, 1).Price);

    [Theory]
    [InlineData(-1)]
    [InlineData(Product.MaxStock + 1)]
    public void Create_rejects_stock_out_of_range(int stock) =>
        Assert.ThrowsAny<ArgumentException>(() => Product.Create(Seller, Category, "Mug", "", 10m, stock));

    [Fact]
    public void Create_requires_a_seller_and_a_category()
    {
        Assert.Throws<ArgumentException>(() => Product.Create(Guid.Empty, Category, "Mug", "", 10m, 1));
        Assert.Throws<ArgumentException>(() => Product.Create(Seller, Guid.Empty, "Mug", "", 10m, 1));
    }

    [Fact]
    public void AdjustStock_cannot_go_below_zero()
    {
        var product = ValidProduct();

        var exception = Assert.Throws<InvalidOperationException>(() => product.AdjustStock(-11));

        Assert.Contains("not enough stock", exception.Message);
        Assert.Equal(10, product.StockQuantity); // unchanged after a failed change
    }

    [Fact]
    public void AdjustStock_adds_and_removes_stock()
    {
        var product = ValidProduct();
        product.AdjustStock(-4);
        product.AdjustStock(2);
        Assert.Equal(8, product.StockQuantity);
    }

    [Fact]
    public void Deactivate_and_Activate_toggle_visibility()
    {
        var product = ValidProduct();
        product.Deactivate();
        Assert.False(product.IsActive);
        product.Activate();
        Assert.True(product.IsActive);
    }

    [Fact]
    public void A_failed_update_leaves_the_product_unchanged()
    {
        var product = ValidProduct();

        Assert.ThrowsAny<ArgumentException>(() => product.UpdateDetails(Category, "New name", "", -5m, 3));

        Assert.Equal("Stoneware mug", product.Name);
        Assert.Equal(18.50m, product.Price);
    }
}
