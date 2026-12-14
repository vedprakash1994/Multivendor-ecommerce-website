namespace Marketplace.Contracts.Orders;

/// <summary>Published after a successful checkout. One part per shop that must ship items.</summary>
public sealed record OrderPlaced(
    Guid OrderId,
    string OrderNumber,
    Guid CustomerId,
    decimal Total,
    DateTimeOffset PlacedAt,
    IReadOnlyList<OrderPlacedSellerPart> Sellers);

public sealed record OrderPlacedSellerPart(Guid SellerId, Guid SellerOrderId, decimal Subtotal, int ItemCount);
