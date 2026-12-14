using Marketplace.Domain.Carts;
using Marketplace.Domain.Orders;

namespace Marketplace.UnitTests.Domain;

public sealed class OrderTests
{
    private static readonly Guid Customer = Guid.NewGuid();
    private static readonly Guid ShopA = Guid.NewGuid();
    private static readonly Guid ShopB = Guid.NewGuid();

    private static OrderLineDraft Line(Guid shop, string name, decimal price, int quantity) =>
        new(shop, Guid.NewGuid(), name, price, quantity);

    [Fact]
    public void An_order_is_split_into_one_part_per_shop()
    {
        var order = Order.Place(Customer, [
            Line(ShopA, "Mug", 18m, 2),
            Line(ShopA, "Bowl", 25m, 1),
            Line(ShopB, "Coffee", 14.50m, 3)]);

        Assert.Equal(2, order.SellerOrders.Count);
        Assert.Equal(61m, order.SellerOrders.Single(part => part.SellerId == ShopA).Subtotal);     // 2*18 + 25
        Assert.Equal(43.50m, order.SellerOrders.Single(part => part.SellerId == ShopB).Subtotal);  // 3*14.50
        Assert.Equal(104.50m, order.Total);
        Assert.All(order.SellerOrders, part => Assert.Equal(SellerOrderStatus.Placed, part.Status));
    }

    [Fact]
    public void Order_number_is_readable_and_unique()
    {
        var first = Order.Place(Customer, [Line(ShopA, "Mug", 18m, 1)]);
        var second = Order.Place(Customer, [Line(ShopA, "Mug", 18m, 1)]);

        Assert.Matches(@"^ML-\d{8}-[0-9A-F]{6}$", first.OrderNumber);
        Assert.NotEqual(first.OrderNumber, second.OrderNumber);
    }

    [Fact]
    public void An_empty_order_is_not_allowed() =>
        Assert.Throws<ArgumentException>(() => Order.Place(Customer, []));

    [Fact]
    public void The_same_product_cannot_appear_twice()
    {
        var product = Guid.NewGuid();
        Assert.Throws<ArgumentException>(() => Order.Place(Customer, [
            new OrderLineDraft(ShopA, product, "Mug", 18m, 1),
            new OrderLineDraft(ShopA, product, "Mug", 18m, 2)]));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void A_line_needs_a_positive_quantity(int quantity) =>
        Assert.ThrowsAny<ArgumentException>(() => Order.Place(Customer, [Line(ShopA, "Mug", 18m, quantity)]));

    [Fact]
    public void A_shop_part_can_be_shipped_once()
    {
        var part = Order.Place(Customer, [Line(ShopA, "Mug", 18m, 1)]).SellerOrders.Single();

        part.MarkShipped();

        Assert.Equal(SellerOrderStatus.Shipped, part.Status);
        Assert.NotNull(part.ShippedAt);
        Assert.Throws<InvalidOperationException>(part.MarkShipped);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(CartItem.MaxQuantity + 1)]
    public void Cart_quantity_must_be_in_range(int quantity) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => CartItem.Create(Customer, Guid.NewGuid(), quantity));
}
