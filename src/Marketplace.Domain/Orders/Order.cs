namespace Marketplace.Domain.Orders;

public enum SellerOrderStatus { Placed, Shipped }

/// <summary>What the customer is buying from one product, captured at checkout.</summary>
public sealed record OrderLineDraft(Guid SellerId, Guid ProductId, string ProductName, decimal UnitPrice, int Quantity);

/// <summary>
/// A customer's order. Because every shop ships its own items, the order is split into
/// one <see cref="SellerOrder"/> per shop. Each seller sees and ships only their part.
/// Names and prices are copied into the order lines (a snapshot), so later product
/// edits never change what the customer paid.
/// </summary>
public sealed class Order
{
    private readonly List<SellerOrder> _sellerOrders = [];
    private Order() { }

    public Guid Id { get; private set; }
    /// <summary>Human-friendly reference, e.g. ML-20261214-3F9A2C.</summary>
    public string OrderNumber { get; private set; } = string.Empty;
    public Guid CustomerId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public decimal Total { get; private set; }
    public IReadOnlyCollection<SellerOrder> SellerOrders => _sellerOrders.AsReadOnly();

    public static Order Place(Guid customerId, IReadOnlyCollection<OrderLineDraft> lines)
    {
        if (customerId == Guid.Empty) throw new ArgumentException("A customer is required.", nameof(customerId));
        ArgumentNullException.ThrowIfNull(lines);
        if (lines.Count == 0) throw new ArgumentException("An order needs at least one item.", nameof(lines));
        if (lines.GroupBy(line => line.ProductId).Any(group => group.Count() > 1))
            throw new ArgumentException("Each product can appear only once in an order.", nameof(lines));

        var now = DateTimeOffset.UtcNow;
        var order = new Order
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            CreatedAt = now,
            OrderNumber = $"ML-{now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}"
        };
        foreach (var shopLines in lines.GroupBy(line => line.SellerId))
            order._sellerOrders.Add(SellerOrder.Create(order.Id, shopLines.Key, shopLines.ToArray()));
        order.Total = order._sellerOrders.Sum(sellerOrder => sellerOrder.Subtotal);
        return order;
    }
}

/// <summary>The part of an order that one shop must ship.</summary>
public sealed class SellerOrder
{
    private readonly List<OrderLine> _lines = [];
    private SellerOrder() { }

    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }
    public Guid SellerId { get; private set; }
    public SellerOrderStatus Status { get; private set; }
    public decimal Subtotal { get; private set; }
    public DateTimeOffset? ShippedAt { get; private set; }
    public IReadOnlyCollection<OrderLine> Lines => _lines.AsReadOnly();

    internal static SellerOrder Create(Guid orderId, Guid sellerId, IReadOnlyCollection<OrderLineDraft> drafts)
    {
        if (sellerId == Guid.Empty) throw new ArgumentException("A seller is required.", nameof(sellerId));
        var sellerOrder = new SellerOrder { Id = Guid.NewGuid(), OrderId = orderId, SellerId = sellerId, Status = SellerOrderStatus.Placed };
        foreach (var draft in drafts) sellerOrder._lines.Add(OrderLine.Create(sellerOrder.Id, draft));
        sellerOrder.Subtotal = sellerOrder._lines.Sum(line => line.LineTotal);
        return sellerOrder;
    }

    public void MarkShipped()
    {
        if (Status == SellerOrderStatus.Shipped) throw new InvalidOperationException("This order has already been shipped.");
        Status = SellerOrderStatus.Shipped;
        ShippedAt = DateTimeOffset.UtcNow;
    }
}

public sealed class OrderLine
{
    private OrderLine() { }

    public Guid Id { get; private set; }
    public Guid SellerOrderId { get; private set; }
    public Guid ProductId { get; private set; }
    public string ProductName { get; private set; } = string.Empty;
    public decimal UnitPrice { get; private set; }
    public int Quantity { get; private set; }
    public decimal LineTotal { get; private set; }

    internal static OrderLine Create(Guid sellerOrderId, OrderLineDraft draft)
    {
        if (draft.ProductId == Guid.Empty) throw new ArgumentException("A product is required.", nameof(draft));
        if (string.IsNullOrWhiteSpace(draft.ProductName)) throw new ArgumentException("A product name is required.", nameof(draft));
        if (draft.UnitPrice <= 0) throw new ArgumentOutOfRangeException(nameof(draft), "Unit price must be greater than 0.");
        if (draft.Quantity <= 0) throw new ArgumentOutOfRangeException(nameof(draft), "Quantity must be at least 1.");
        return new OrderLine
        {
            Id = Guid.NewGuid(),
            SellerOrderId = sellerOrderId,
            ProductId = draft.ProductId,
            ProductName = draft.ProductName,
            UnitPrice = draft.UnitPrice,
            Quantity = draft.Quantity,
            LineTotal = draft.UnitPrice * draft.Quantity
        };
    }
}
