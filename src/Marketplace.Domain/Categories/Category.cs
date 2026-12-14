namespace Marketplace.Domain.Categories;

/// <summary>A product category such as "Ceramics". Every product belongs to exactly one.</summary>
public sealed class Category
{
    public const int NameMaxLength = 100;
    public const int SlugMaxLength = 100;

    private Category() { }
    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    /// <summary>URL-friendly name, e.g. "coffee-and-tea".</summary>
    public string Slug { get; private set; } = string.Empty;
    public int SortOrder { get; private set; }
}
