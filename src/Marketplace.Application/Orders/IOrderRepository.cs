using Marketplace.Domain.Orders;

namespace Marketplace.Application.Orders;

public sealed record OrderLineView(Guid ProductId, string ProductName, decimal UnitPrice, int Quantity, decimal LineTotal);
public sealed record SellerOrderView(Guid Id, Guid SellerId, string ShopName, string Status, decimal Subtotal, DateTimeOffset? ShippedAt, IReadOnlyList<OrderLineView> Lines);
public sealed record OrderView(Guid Id, string OrderNumber, DateTimeOffset CreatedAt, decimal Total, string Status, IReadOnlyList<SellerOrderView> Shops);
public sealed record OrderSummary(Guid Id, string OrderNumber, DateTimeOffset CreatedAt, decimal Total, string Status, int ItemCount, int ShopCount);

/// <summary>What a seller sees: only their own part of each order.</summary>
public sealed record IncomingOrderView(
    Guid Id, Guid OrderId, string OrderNumber, DateTimeOffset CreatedAt, string CustomerEmail,
    string Status, decimal Subtotal, DateTimeOffset? ShippedAt, IReadOnlyList<OrderLineView> Lines);

public interface IOrderRepository
{
    void Add(Order order);
    Task<OrderView?> GetForCustomerAsync(Guid orderId, Guid customerId, CancellationToken cancellationToken);
    Task<IReadOnlyList<OrderSummary>> ListForCustomerAsync(Guid customerId, CancellationToken cancellationToken);
    Task<IReadOnlyList<IncomingOrderView>> ListForSellerAsync(Guid sellerId, CancellationToken cancellationToken);
    /// <summary>Ownership check: only returns the seller order if it belongs to this shop.</summary>
    Task<SellerOrder?> FindSellerOrderAsync(Guid sellerOrderId, Guid sellerId, CancellationToken cancellationToken);
}

public static class OrderStatusText
{
    /// <summary>The customer-facing status of a whole order, derived from its shops' statuses.</summary>
    public static string For(IEnumerable<string> sellerStatuses)
    {
        var statuses = sellerStatuses.ToArray();
        var shipped = statuses.Count(status => status == nameof(SellerOrderStatus.Shipped));
        return shipped == 0 ? "Placed" : shipped == statuses.Length ? "Shipped" : "Partially shipped";
    }
}
