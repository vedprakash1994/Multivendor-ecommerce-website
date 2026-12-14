using Marketplace.Application.Categories;
using Microsoft.AspNetCore.Mvc;

namespace Marketplace.Api.Controllers;

[ApiController]
[Route("api/categories")]
public sealed class CategoriesController(ICategoryRepository categories) : ControllerBase
{
    /// <summary>All categories with how many catalog products each has.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CategoryView>>> Get(CancellationToken cancellationToken) =>
        Ok(await categories.ListWithCountsAsync(cancellationToken));
}
