using System.Net;
using System.Net.Http.Json;
using Marketplace.Api.IntegrationTests.Infrastructure;

namespace Marketplace.Api.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class CatalogTests(MarketplaceApiFactory factory) : ApiTestBase(factory)
{
    private Task<CatalogPage?> GetCatalog(string query) => Anonymous.GetFromJsonAsync<CatalogPage>($"/api/products?{query}");

    [Fact]
    public async Task Demo_products_and_categories_come_from_the_migrations()
    {
        var categories = await Anonymous.GetFromJsonAsync<List<CategoryItem>>("/api/categories");
        var coffee = await GetCatalog($"categoryId={Coffee}");

        Assert.Equal(8, categories!.Count);
        Assert.Contains(coffee!.Items, item => item is { Name: "Demo coffee beans", ShopName: "Northside Roastery" });
    }

    [Fact]
    public async Task Search_matches_product_and_shop_names()
    {
        var (seller, _, shopName) = await CreateApprovedSellerAsync();
        var name = Unique("Speckled bowl");
        await CreateProductAsync(seller, name);

        var byProduct = await GetCatalog($"search={Uri.EscapeDataString(name)}");
        var byShop = await GetCatalog($"search={Uri.EscapeDataString(shopName)}");

        Assert.Equal(name, Assert.Single(byProduct!.Items).Name);
        Assert.Contains(byShop!.Items, item => item.Name == name);
    }

    [Fact]
    public async Task Hidden_products_are_not_in_the_catalog()
    {
        var (seller, _, _) = await CreateApprovedSellerAsync();
        var product = await CreateProductAsync(seller, Unique("Hidden vase"));
        await seller.PostAsync($"/api/seller/products/{product.Id}/deactivate", null);

        var result = await GetCatalog($"search={Uri.EscapeDataString(product.Name)}");

        Assert.Empty(result!.Items);
    }

    [Fact]
    public async Task Filters_sorting_and_paging_work_together()
    {
        var (seller, _, shopName) = await CreateApprovedSellerAsync();
        await CreateProductAsync(seller, Unique("Cheap cup"), price: 5m);
        await CreateProductAsync(seller, Unique("Mid cup"), price: 25m);
        await CreateProductAsync(seller, Unique("Dear cup"), price: 95m);
        await CreateProductAsync(seller, Unique("Empty cup"), price: 40m, stock: 0);
        var shop = Uri.EscapeDataString(shopName);

        var sorted = await GetCatalog($"search={shop}&sort=price_desc");
        var page1 = await GetCatalog($"search={shop}&sort=price_asc&pageSize=2&page=1");
        var page2 = await GetCatalog($"search={shop}&sort=price_asc&pageSize=2&page=2");
        var priceRange = await GetCatalog($"search={shop}&minPrice=10&maxPrice=50");
        var inStock = await GetCatalog($"search={shop}&inStock=true");

        Assert.Equal(new[] { 95m, 40m, 25m, 5m }, sorted!.Items.Select(item => item.Price));
        Assert.Equal(2, page1!.TotalPages);
        Assert.Equal(new[] { 5m, 25m }, page1.Items.Select(item => item.Price));
        Assert.Equal(new[] { 40m, 95m }, page2!.Items.Select(item => item.Price));
        Assert.Equal(new[] { 25m, 40m }, priceRange!.Items.Select(item => item.Price).Order());
        Assert.Equal(3, inStock!.TotalCount);
    }

    [Theory]
    [InlineData("pageSize=500")]
    [InlineData("page=0")]
    [InlineData("minPrice=50&maxPrice=10")]
    [InlineData("sort=drop_table")]
    public async Task Invalid_queries_get_400(string query) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await Anonymous.GetAsync($"/api/products?{query}")).StatusCode);

    [Theory]
    [InlineData("' OR 1=1 --")]
    [InlineData("%")]
    [InlineData("_")]
    public async Task Special_characters_are_searched_literally(string text)
    {
        var result = await GetCatalog($"search={Uri.EscapeDataString(text)}");
        Assert.Equal(0, result!.TotalCount);
    }
}
