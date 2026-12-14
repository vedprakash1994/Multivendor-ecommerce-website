namespace Marketplace.Application.Categories;

public sealed record CategoryView(Guid Id, string Name, string Slug, int ProductCount);

public interface ICategoryRepository
{
    Task<bool> ExistsAsync(Guid categoryId, CancellationToken cancellationToken);

    /// <summary>All categories with the number of products visible in the public catalog.</summary>
    Task<IReadOnlyList<CategoryView>> ListWithCountsAsync(CancellationToken cancellationToken);
}
