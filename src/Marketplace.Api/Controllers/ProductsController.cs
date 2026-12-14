using System.ComponentModel.DataAnnotations;
using Marketplace.Application.Products.Catalog;
using Marketplace.Application.Products.ListProducts;
using Microsoft.AspNetCore.Mvc;

namespace Marketplace.Api.Controllers;

/// <summary>
/// Query-string parameters for GET /api/products. Invalid values return 400 with
/// field errors before any SQL runs, e.g. ?pageSize=500 or ?minPrice=50&amp;maxPrice=10.
/// </summary>
public sealed class CatalogRequest : IValidatableObject
{
    [StringLength(CatalogQuery.MaxSearchLength)] public string? Search { get; init; }
    public Guid? CategoryId { get; init; }
    public Guid? SellerId { get; init; }
    [Range(0, 1_000_000)] public decimal? MinPrice { get; init; }
    [Range(0, 1_000_000)] public decimal? MaxPrice { get; init; }
    public bool InStock { get; init; }
    [RegularExpression("^(name|price_asc|price_desc|newest)$", ErrorMessage = "Sort must be name, price_asc, price_desc or newest.")]
    public string? Sort { get; init; }
    [Range(1, 10_000)] public int Page { get; init; } = 1;
    [Range(1, CatalogQuery.MaxPageSize)] public int PageSize { get; init; } = CatalogQuery.DefaultPageSize;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (MinPrice is { } min && MaxPrice is { } max && min > max)
            yield return new ValidationResult("MinPrice cannot be greater than MaxPrice.", [nameof(MinPrice), nameof(MaxPrice)]);
    }

    public CatalogQuery ToQuery() => new(Search, CategoryId, SellerId, MinPrice, MaxPrice, InStock,
        Sort switch
        {
            "price_asc" => CatalogSort.PriceAsc,
            "price_desc" => CatalogSort.PriceDesc,
            "newest" => CatalogSort.Newest,
            _ => CatalogSort.Name
        },
        Page, PageSize);
}

[ApiController]
[Route("api/products")]
public sealed class ProductsController(ListProductsHandler handler) : ControllerBase
{
    /// <summary>Public catalog with search, filters, sorting and paging.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<ProductListItem>>> Get([FromQuery] CatalogRequest request, CancellationToken cancellationToken) =>
        Ok(await handler.Handle(request.ToQuery(), cancellationToken));
}
