using Marketplace.Application.Common;
using Marketplace.Application.Persistence;
using Marketplace.Application.Sellers;
using Marketplace.Domain.Sellers;

namespace Marketplace.Application.Orders;

/// <summary>Reading orders (customer side and seller side) and shipping a seller's part.</summary>
public sealed class OrderService(IOrderRepository orders, ISellerRepository sellers, IUnitOfWork unitOfWork)
{
    public Task<IReadOnlyList<OrderSummary>> ListMineAsync(Guid userId, CancellationToken cancellationToken) =>
        orders.ListForCustomerAsync(userId, cancellationToken);

    /// <summary>Another customer's order id gives NotFound, like an id that does not exist.</summary>
    public async Task<ServiceResult<OrderView>> GetMineAsync(Guid userId, Guid orderId, CancellationToken cancellationToken)
    {
        var order = await orders.GetForCustomerAsync(orderId, userId, cancellationToken);
        return order is null
            ? ServiceResult<OrderView>.Fail(ServiceError.NotFound, "Order not found.")
            : ServiceResult<OrderView>.Ok(order);
    }

    public async Task<ServiceResult<IReadOnlyList<IncomingOrderView>>> ListForSellerAsync(Guid userId, CancellationToken cancellationToken)
    {
        var shop = await sellers.FindByUserIdAsync(userId, cancellationToken);
        if (shop is not { Status: SellerStatus.Approved })
            return ServiceResult<IReadOnlyList<IncomingOrderView>>.Fail(ServiceError.Forbidden, "You need an approved shop.");
        return ServiceResult<IReadOnlyList<IncomingOrderView>>.Ok(await orders.ListForSellerAsync(shop.Id, cancellationToken));
    }

    public async Task<ServiceResult<string>> ShipAsync(Guid userId, Guid sellerOrderId, CancellationToken cancellationToken)
    {
        var shop = await sellers.FindByUserIdAsync(userId, cancellationToken);
        if (shop is not { Status: SellerStatus.Approved })
            return ServiceResult<string>.Fail(ServiceError.Forbidden, "You need an approved shop.");
        var sellerOrder = await orders.FindSellerOrderAsync(sellerOrderId, shop.Id, cancellationToken);
        if (sellerOrder is null) return ServiceResult<string>.Fail(ServiceError.NotFound, "Order not found.");

        try
        {
            sellerOrder.MarkShipped();
        }
        catch (InvalidOperationException exception)
        {
            return ServiceResult<string>.Fail(ServiceError.Conflict, exception.Message);
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ServiceResult<string>.Ok(sellerOrder.Status.ToString());
    }
}
