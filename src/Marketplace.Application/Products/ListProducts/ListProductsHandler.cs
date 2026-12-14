namespace Marketplace.Application.Products.ListProducts;

public sealed record ProductListItem(Guid Id, Guid SellerId, string ShopName, string Name, string Description, decimal Price, int StockQuantity);

public sealed class ListProductsHandler(IProductRepository repository)
{
    public Task<IReadOnlyList<ProductListItem>> Handle(CancellationToken cancellationToken) =>
        repository.GetCatalogAsync(cancellationToken);
}
