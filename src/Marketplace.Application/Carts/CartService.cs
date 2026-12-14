using Marketplace.Application.Common;
using Marketplace.Application.Persistence;
using Marketplace.Application.Products;
using Marketplace.Application.Sellers;
using Marketplace.Domain.Carts;

namespace Marketplace.Application.Carts;

public sealed record CartView(IReadOnlyList<CartLineView> Lines, int ItemCount, decimal Total, bool CanCheckout);

/// <summary>The signed-in user's cart. The user id always comes from the token.</summary>
public sealed class CartService(ICartRepository carts, IProductRepository products, ISellerRepository sellers, IUnitOfWork unitOfWork)
{
    public async Task<CartView> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        var lines = await carts.GetLinesAsync(userId, cancellationToken);
        return new CartView(lines, lines.Sum(line => line.Quantity), lines.Sum(line => line.LineTotal),
            lines.Count > 0 && lines.All(line => line.Problem is null));
    }

    /// <summary>Adds the product or changes its quantity (an "upsert").</summary>
    public async Task<ServiceResult<CartView>> SetQuantityAsync(Guid userId, Guid productId, int quantity, CancellationToken cancellationToken)
    {
        if (quantity is < 1 or > CartItem.MaxQuantity)
            return ServiceResult<CartView>.Fail(ServiceError.Invalid, $"Quantity must be between 1 and {CartItem.MaxQuantity}.");

        var found = (await products.GetForPurchaseAsync([productId], cancellationToken)).SingleOrDefault();
        if (found is null || !found.Product.IsActive || !found.ShopApproved)
            return ServiceResult<CartView>.Fail(ServiceError.NotFound, "Product not found.");

        var myShop = await sellers.FindByUserIdAsync(userId, cancellationToken);
        if (myShop is not null && myShop.Id == found.Product.SellerId)
            return ServiceResult<CartView>.Fail(ServiceError.Invalid, "You cannot buy from your own shop.");

        if (quantity > found.Product.StockQuantity)
            return ServiceResult<CartView>.Fail(ServiceError.Conflict,
                found.Product.StockQuantity == 0 ? "This product is sold out." : $"Only {found.Product.StockQuantity} left in stock.");

        var item = await carts.FindAsync(userId, productId, cancellationToken);
        if (item is null) carts.Add(CartItem.Create(userId, productId, quantity));
        else item.SetQuantity(quantity);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ServiceResult<CartView>.Ok(await GetAsync(userId, cancellationToken));
    }

    public async Task<ServiceResult<CartView>> RemoveAsync(Guid userId, Guid productId, CancellationToken cancellationToken)
    {
        var item = await carts.FindAsync(userId, productId, cancellationToken);
        if (item is null) return ServiceResult<CartView>.Fail(ServiceError.NotFound, "That product is not in your cart.");
        carts.Remove(item);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ServiceResult<CartView>.Ok(await GetAsync(userId, cancellationToken));
    }
}
