using Marketplace.Application.Carts;
using Marketplace.Application.Common;
using Marketplace.Application.Messaging;
using Marketplace.Application.Persistence;
using Marketplace.Application.Products;
using Marketplace.Application.Sellers;
using Marketplace.Contracts.Orders;
using Marketplace.Domain.Orders;

namespace Marketplace.Application.Orders;

/// <summary>
/// Turns the signed-in user's cart into an order, in ONE database transaction:
/// re-check every product, reduce stock, create the split order, empty the cart.
/// If another customer bought the same stock at the same moment, the product's
/// RowVersion makes the save fail and nothing is changed (optimistic concurrency).
/// </summary>
public sealed class CheckoutService(
    ICartRepository carts,
    IProductRepository products,
    ISellerRepository sellers,
    IOrderRepository orders,
    IUnitOfWork unitOfWork,
    IMessagePublisher publisher)
{
    public const string StockChangedMessage = "Stock changed while you were checking out. Please review your cart and try again.";

    public async Task<ServiceResult<OrderView>> PlaceOrderAsync(Guid userId, CancellationToken cancellationToken)
    {
        var items = await carts.GetItemsAsync(userId, cancellationToken);
        if (items.Count == 0) return ServiceResult<OrderView>.Fail(ServiceError.Invalid, "Your cart is empty.");

        var found = (await products.GetForPurchaseAsync(items.Select(item => item.ProductId).ToArray(), cancellationToken))
            .ToDictionary(entry => entry.Product.Id);
        var myShop = await sellers.FindByUserIdAsync(userId, cancellationToken);

        // 1. Re-check everything: the cart may be hours old. Prices come from the database, never the client.
        var problems = new List<string>();
        var drafts = new List<OrderLineDraft>();
        foreach (var item in items)
        {
            if (!found.TryGetValue(item.ProductId, out var entry) || !entry.Product.IsActive || !entry.ShopApproved)
                problems.Add("An item in your cart is no longer available.");
            else if (myShop is not null && entry.Product.SellerId == myShop.Id)
                problems.Add($"You cannot buy \"{entry.Product.Name}\" from your own shop.");
            else if (item.Quantity > entry.Product.StockQuantity)
                problems.Add(entry.Product.StockQuantity == 0
                    ? $"\"{entry.Product.Name}\" is sold out."
                    : $"Only {entry.Product.StockQuantity} of \"{entry.Product.Name}\" left.");
            else
                drafts.Add(new OrderLineDraft(entry.Product.SellerId, entry.Product.Id, entry.Product.Name, entry.Product.Price, item.Quantity));
        }
        if (problems.Count > 0) return ServiceResult<OrderView>.Fail(ServiceError.Conflict, string.Join(" ", problems.Distinct()));

        // 2. Reserve stock, create the order, empty the cart; all saved together.
        foreach (var item in items) found[item.ProductId].Product.AdjustStock(-item.Quantity);
        var order = Order.Place(userId, drafts);
        orders.Add(order);
        foreach (var item in items) carts.Remove(item);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            return ServiceResult<OrderView>.Fail(ServiceError.Conflict, StockChangedMessage);
        }

        // 3. Tell the rest of the system (sellers get notified). Best effort: see docs about the outbox pattern.
        await publisher.PublishAsync(new OrderPlaced(order.Id, order.OrderNumber, order.CustomerId, order.Total, order.CreatedAt,
            order.SellerOrders.Select(part => new OrderPlacedSellerPart(part.SellerId, part.Id, part.Subtotal, part.Lines.Sum(line => line.Quantity))).ToArray()),
            cancellationToken);

        var view = await orders.GetForCustomerAsync(order.Id, userId, cancellationToken);
        return ServiceResult<OrderView>.Ok(view!);
    }
}
