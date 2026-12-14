using Marketplace.Application.Orders;
using Marketplace.Domain.Orders;
using Marketplace.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.Infrastructure.Orders;

public sealed class SqlOrderRepository(MarketplaceDbContext dbContext) : IOrderRepository
{
    public void Add(Order order) => dbContext.Orders.Add(order);

    public async Task<OrderView?> GetForCustomerAsync(Guid orderId, Guid customerId, CancellationToken cancellationToken)
    {
        // Ownership in the WHERE clause: another customer's order is simply not found.
        var order = await dbContext.Orders.AsNoTracking()
            .Include(item => item.SellerOrders).ThenInclude(sellerOrder => sellerOrder.Lines)
            .AsSplitQuery()
            .SingleOrDefaultAsync(item => item.Id == orderId && item.CustomerId == customerId, cancellationToken);
        if (order is null) return null;

        var sellerIds = order.SellerOrders.Select(sellerOrder => sellerOrder.SellerId).ToArray();
        var shopNames = await dbContext.Sellers.AsNoTracking().Where(seller => sellerIds.Contains(seller.Id))
            .ToDictionaryAsync(seller => seller.Id, seller => seller.ShopName, cancellationToken);

        var shops = order.SellerOrders.OrderBy(sellerOrder => shopNames.GetValueOrDefault(sellerOrder.SellerId))
            .Select(sellerOrder => new SellerOrderView(sellerOrder.Id, sellerOrder.SellerId, shopNames.GetValueOrDefault(sellerOrder.SellerId, "Shop"),
                sellerOrder.Status.ToString(), sellerOrder.Subtotal, sellerOrder.ShippedAt, ToLines(sellerOrder.Lines)))
            .ToArray();
        return new OrderView(order.Id, order.OrderNumber, order.CreatedAt, order.Total,
            OrderStatusText.For(shops.Select(shop => shop.Status)), shops);
    }

    public async Task<IReadOnlyList<OrderSummary>> ListForCustomerAsync(Guid customerId, CancellationToken cancellationToken)
    {
        var orders = await dbContext.Orders.AsNoTracking()
            .Where(order => order.CustomerId == customerId)
            .OrderByDescending(order => order.CreatedAt)
            .Select(order => new
            {
                order.Id, order.OrderNumber, order.CreatedAt, order.Total,
                Statuses = order.SellerOrders.Select(sellerOrder => sellerOrder.Status).ToList(),
                ItemCount = order.SellerOrders.SelectMany(sellerOrder => sellerOrder.Lines).Sum(line => line.Quantity)
            })
            .ToListAsync(cancellationToken);
        return orders.Select(order => new OrderSummary(order.Id, order.OrderNumber, order.CreatedAt, order.Total,
            OrderStatusText.For(order.Statuses.Select(status => status.ToString())), order.ItemCount, order.Statuses.Count)).ToArray();
    }

    public async Task<IReadOnlyList<IncomingOrderView>> ListForSellerAsync(Guid sellerId, CancellationToken cancellationToken)
    {
        // Query 1: this shop's parts of orders, with order number and customer email.
        var rows = await (
            from sellerOrder in dbContext.SellerOrders.AsNoTracking()
            join order in dbContext.Orders.AsNoTracking() on sellerOrder.OrderId equals order.Id
            join customer in dbContext.Users.AsNoTracking() on order.CustomerId equals customer.Id
            where sellerOrder.SellerId == sellerId
            orderby order.CreatedAt descending
            select new { sellerOrder.Id, sellerOrder.OrderId, order.OrderNumber, order.CreatedAt, customer.Email,
                sellerOrder.Status, sellerOrder.Subtotal, sellerOrder.ShippedAt })
            .ToListAsync(cancellationToken);

        // Query 2: their lines, grouped in memory (avoids one query per order: the "N+1" problem).
        var ids = rows.Select(row => row.Id).ToArray();
        var lines = (await dbContext.Set<OrderLine>().AsNoTracking()
                .Where(line => ids.Contains(line.SellerOrderId)).ToListAsync(cancellationToken))
            .ToLookup(line => line.SellerOrderId);

        return rows.Select(row => new IncomingOrderView(row.Id, row.OrderId, row.OrderNumber, row.CreatedAt, row.Email,
            row.Status.ToString(), row.Subtotal, row.ShippedAt, ToLines(lines[row.Id]))).ToArray();
    }

    public Task<SellerOrder?> FindSellerOrderAsync(Guid sellerOrderId, Guid sellerId, CancellationToken cancellationToken) =>
        dbContext.SellerOrders.SingleOrDefaultAsync(sellerOrder => sellerOrder.Id == sellerOrderId && sellerOrder.SellerId == sellerId, cancellationToken);

    private static OrderLineView[] ToLines(IEnumerable<OrderLine> lines) =>
        lines.OrderBy(line => line.ProductName)
            .Select(line => new OrderLineView(line.ProductId, line.ProductName, line.UnitPrice, line.Quantity, line.LineTotal)).ToArray();
}
