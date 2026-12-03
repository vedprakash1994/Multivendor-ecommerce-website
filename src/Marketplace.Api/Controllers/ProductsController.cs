using Marketplace.Application.Products.ListProducts;
using Microsoft.AspNetCore.Mvc;

namespace Marketplace.Api.Controllers;

[ApiController]
[Route("api/products")]
public sealed class ProductsController(ListProductsHandler handler) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ProductListItem>>> Get(CancellationToken cancellationToken) =>
        Ok(await handler.Handle(cancellationToken));
}
