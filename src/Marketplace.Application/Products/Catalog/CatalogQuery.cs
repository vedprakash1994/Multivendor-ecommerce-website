namespace Marketplace.Application.Products.Catalog;

public enum CatalogSort { Name, PriceAsc, PriceDesc, Newest }

/// <summary>Filters, sort and page for the public catalog. Every field is optional.</summary>
public sealed record CatalogQuery(
    string? Search,
    Guid? CategoryId,
    Guid? SellerId,
    decimal? MinPrice,
    decimal? MaxPrice,
    bool InStockOnly,
    CatalogSort Sort,
    int Page,
    int PageSize)
{
    public const int MaxPageSize = 48;
    public const int DefaultPageSize = 12;
    public const int MaxSearchLength = 100;
}

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => TotalCount == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}
