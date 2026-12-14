using Marketplace.Application.Categories;
using Marketplace.Application.Common;
using Marketplace.Application.Persistence;
using Marketplace.Application.Sellers;
using Marketplace.Domain.Products;
using Marketplace.Domain.Sellers;

namespace Marketplace.Application.Products.SellerProducts;

public sealed record SellerProductInput(Guid CategoryId, string Name, string? Description, decimal Price, int StockQuantity);
public sealed record SellerProductView(Guid Id, Guid CategoryId, string Name, string Description, decimal Price, int StockQuantity, bool IsActive);

/// <summary>
/// A seller manages the products of their own shop. Every method starts from the
/// signed-in user id, finds that user's approved shop, and only ever touches
/// products of that shop. A product of another shop is reported as "not found"
/// (404), so sellers cannot even discover which ids exist elsewhere.
/// </summary>
public sealed class SellerProductService(
    ISellerRepository sellers, IProductRepository products, ICategoryRepository categories, IUnitOfWork unitOfWork)
{
    public async Task<ServiceResult<IReadOnlyList<SellerProductView>>> ListAsync(Guid userId, CancellationToken cancellationToken)
    {
        var shop = await GetApprovedShopAsync(userId, cancellationToken);
        if (shop is null) return ServiceResult<IReadOnlyList<SellerProductView>>.Fail(ServiceError.Forbidden, NoShop);
        var items = await products.ListBySellerAsync(shop.Id, cancellationToken);
        return ServiceResult<IReadOnlyList<SellerProductView>>.Ok(items.Select(ToView).ToArray());
    }

    public async Task<ServiceResult<SellerProductView>> GetAsync(Guid userId, Guid productId, CancellationToken cancellationToken)
    {
        var shop = await GetApprovedShopAsync(userId, cancellationToken);
        if (shop is null) return ServiceResult<SellerProductView>.Fail(ServiceError.Forbidden, NoShop);
        var product = await products.FindForSellerAsync(productId, shop.Id, cancellationToken);
        return product is null
            ? ServiceResult<SellerProductView>.Fail(ServiceError.NotFound, NotFound)
            : ServiceResult<SellerProductView>.Ok(ToView(product));
    }

    public async Task<ServiceResult<SellerProductView>> CreateAsync(Guid userId, SellerProductInput input, CancellationToken cancellationToken)
    {
        var shop = await GetApprovedShopAsync(userId, cancellationToken);
        if (shop is null) return ServiceResult<SellerProductView>.Fail(ServiceError.Forbidden, NoShop);
        if (!await categories.ExistsAsync(input.CategoryId, cancellationToken))
            return ServiceResult<SellerProductView>.Fail(ServiceError.Invalid, UnknownCategory);
        Product product;
        try
        {
            product = Product.Create(shop.Id, input.CategoryId, input.Name, input.Description ?? string.Empty, input.Price, input.StockQuantity);
        }
        catch (ArgumentException exception)
        {
            return ServiceResult<SellerProductView>.Fail(ServiceError.Invalid, ExceptionMessages.Clean(exception));
        }
        products.Add(product);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ServiceResult<SellerProductView>.Ok(ToView(product));
    }

    public async Task<ServiceResult<SellerProductView>> UpdateAsync(Guid userId, Guid productId, SellerProductInput input, CancellationToken cancellationToken)
    {
        if (!await categories.ExistsAsync(input.CategoryId, cancellationToken))
            return ServiceResult<SellerProductView>.Fail(ServiceError.Invalid, UnknownCategory);
        return await ChangeAsync(userId, productId, product =>
            product.UpdateDetails(input.CategoryId, input.Name, input.Description ?? string.Empty, input.Price, input.StockQuantity), cancellationToken);
    }

    public Task<ServiceResult<SellerProductView>> SetActiveAsync(Guid userId, Guid productId, bool active, CancellationToken cancellationToken) =>
        ChangeAsync(userId, productId, product => { if (active) product.Activate(); else product.Deactivate(); }, cancellationToken);

    private async Task<ServiceResult<SellerProductView>> ChangeAsync(
        Guid userId, Guid productId, Action<Product> change, CancellationToken cancellationToken)
    {
        var shop = await GetApprovedShopAsync(userId, cancellationToken);
        if (shop is null) return ServiceResult<SellerProductView>.Fail(ServiceError.Forbidden, NoShop);
        var product = await products.FindForSellerAsync(productId, shop.Id, cancellationToken);
        if (product is null) return ServiceResult<SellerProductView>.Fail(ServiceError.NotFound, NotFound);
        try
        {
            change(product);
        }
        catch (ArgumentException exception)
        {
            return ServiceResult<SellerProductView>.Fail(ServiceError.Invalid, ExceptionMessages.Clean(exception));
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ServiceResult<SellerProductView>.Ok(ToView(product));
    }

    private async Task<Seller?> GetApprovedShopAsync(Guid userId, CancellationToken cancellationToken)
    {
        var shop = await sellers.FindByUserIdAsync(userId, cancellationToken);
        return shop is { Status: SellerStatus.Approved } ? shop : null;
    }

    private const string NoShop = "You need an approved shop to manage products.";
    private const string NotFound = "Product not found.";
    private const string UnknownCategory = "Choose a valid category.";

    private static SellerProductView ToView(Product product) =>
        new(product.Id, product.CategoryId, product.Name, product.Description, product.Price, product.StockQuantity, product.IsActive);
}
