using Marketplace.Application.Products.Catalog;

namespace Marketplace.Application.Products.ListProducts;

public sealed record ProductListItem(
    Guid Id, Guid SellerId, string ShopName, Guid CategoryId, string CategoryName,
    string Name, string Description, decimal Price, int StockQuantity);

public sealed class ListProductsHandler(IProductRepository repository)
{
    public Task<PagedResult<ProductListItem>> Handle(CatalogQuery query, CancellationToken cancellationToken)
    {
        // Normalise input so the repository always gets safe values.
        var search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim();
        if (search is { Length: > CatalogQuery.MaxSearchLength }) search = search[..CatalogQuery.MaxSearchLength];
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, CatalogQuery.MaxPageSize);
        return repository.SearchCatalogAsync(query with { Search = search, Page = page, PageSize = pageSize }, cancellationToken);
    }
}
