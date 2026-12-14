using Marketplace.Application.Products.Catalog;
using Marketplace.Application.Products.ListProducts;
using Marketplace.UnitTests.Fakes;

namespace Marketplace.UnitTests.Application;

public sealed class ListProductsHandlerTests
{
    private readonly FakeProductRepository _repository = new();

    private Task Handle(string? search = null, int page = 1, int pageSize = 12) =>
        new ListProductsHandler(_repository).Handle(
            new CatalogQuery(search, null, null, null, null, false, CatalogSort.Name, page, pageSize), CancellationToken.None);

    [Fact]
    public async Task Search_text_is_trimmed_and_blank_means_no_search()
    {
        await Handle(search: "  mug  ");
        Assert.Equal("mug", _repository.LastQuery!.Search);

        await Handle(search: "   ");
        Assert.Null(_repository.LastQuery!.Search);
    }

    [Fact]
    public async Task Long_search_text_is_cut_to_the_maximum_length()
    {
        await Handle(search: new string('a', 500));
        Assert.Equal(CatalogQuery.MaxSearchLength, _repository.LastQuery!.Search!.Length);
    }

    [Theory]
    [InlineData(0, 12, 1, 12)]
    [InlineData(-5, 12, 1, 12)]
    [InlineData(3, 0, 3, 1)]
    [InlineData(1, 1000, 1, CatalogQuery.MaxPageSize)]
    public async Task Page_and_page_size_are_kept_in_safe_ranges(int page, int pageSize, int expectedPage, int expectedPageSize)
    {
        await Handle(page: page, pageSize: pageSize);
        Assert.Equal(expectedPage, _repository.LastQuery!.Page);
        Assert.Equal(expectedPageSize, _repository.LastQuery!.PageSize);
    }

    [Fact]
    public void Total_pages_rounds_up()
    {
        Assert.Equal(3, new PagedResult<int>([], 1, 12, 25).TotalPages);
        Assert.Equal(0, new PagedResult<int>([], 1, 12, 0).TotalPages);
    }
}
