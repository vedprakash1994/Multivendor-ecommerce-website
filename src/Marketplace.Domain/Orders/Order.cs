namespace Marketplace.Domain.Orders;

public enum OrderStatus { Pending, Confirmed, Fulfilled, Cancelled }

public sealed class Order
{
    private readonly List<SellerOrder> _sellerOrders = [];
    private Order() { }
    public Guid Id { get; private set; }
    public Guid CustomerId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public OrderStatus Status { get; private set; }
    public IReadOnlyCollection<SellerOrder> SellerOrders => _sellerOrders.AsReadOnly();

    public static Order Create(Guid customerId, IEnumerable<SellerOrder> sellerOrders)
    {
        ArgumentNullException.ThrowIfNull(sellerOrders);
        var groups = sellerOrders.ToList();
        if (customerId == Guid.Empty) throw new ArgumentException("A customer is required.", nameof(customerId));
        if (groups.Count == 0) throw new ArgumentException("An order must include seller items.", nameof(sellerOrders));
        var order = new Order { Id = Guid.NewGuid(), CustomerId = customerId, CreatedAt = DateTimeOffset.UtcNow, Status = OrderStatus.Pending };
        order._sellerOrders.AddRange(groups);
        return order;
    }
}

public sealed record SellerOrder(Guid Id, Guid SellerId, IReadOnlyCollection<OrderLine> Lines)
{
    public decimal Total => Lines.Sum(line => line.UnitPrice * line.Quantity);
}

public sealed record OrderLine(Guid ProductId, string ProductName, decimal UnitPrice, int Quantity);
