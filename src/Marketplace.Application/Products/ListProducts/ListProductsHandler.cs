using Marketplace.Application.Products;

namespace Marketplace.Application.Products.ListProducts;

public sealed record ProductListItem(Guid Id, Guid SellerId, string Name, decimal Price, int StockQuantity);

public sealed class ListProductsHandler(IProductRepository repository)
{
    public async Task<IReadOnlyList<ProductListItem>> Handle(CancellationToken cancellationToken)
    {
        var products = await repository.GetActiveAsync(cancellationToken);
        return products.Select(product => new ProductListItem(product.Id, product.SellerId, product.Name, product.Price, product.StockQuantity)).ToArray();
    }
}
