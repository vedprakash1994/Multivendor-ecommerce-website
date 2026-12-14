using Marketplace.Application.Common;
using Marketplace.Application.Products.SellerProducts;
using Marketplace.Domain.Products;
using Marketplace.Domain.Sellers;
using Marketplace.UnitTests.Fakes;

namespace Marketplace.UnitTests.Application;

public sealed class SellerProductServiceTests
{
    private readonly FakeSellerRepository _sellers = new();
    private readonly FakeProductRepository _products = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly SellerProductService _service;
    private static readonly CancellationToken None = CancellationToken.None;
    private static readonly Guid Ceramics = FakeCategoryRepository.Ceramics;

    public SellerProductServiceTests() =>
        _service = new SellerProductService(_sellers, _products, new FakeCategoryRepository(), _unitOfWork);

    private static SellerProductInput Mug(decimal price = 18m) => new(Ceramics, "Stoneware mug", "Hand-thrown.", price, 5);

    [Fact]
    public async Task A_user_without_a_shop_is_forbidden()
    {
        var result = await _service.CreateAsync(Guid.NewGuid(), Mug(), None);
        Assert.Equal(ServiceError.Forbidden, result.Error);
    }

    [Fact]
    public async Task A_pending_shop_cannot_add_products()
    {
        var userId = Guid.NewGuid();
        _sellers.Add(Seller.Apply(userId, "Clay Studio", ""));

        var result = await _service.CreateAsync(userId, Mug(), None);

        Assert.Equal(ServiceError.Forbidden, result.Error);
        Assert.Empty(_products.Products);
    }

    [Fact]
    public async Task An_approved_seller_creates_a_product_in_their_own_shop()
    {
        var userId = Guid.NewGuid();
        var shop = _sellers.AddApproved(userId, "Clay Studio");

        var result = await _service.CreateAsync(userId, Mug(), None);

        Assert.True(result.Succeeded);
        Assert.Equal(shop.Id, _products.Products.Single().SellerId); // shop comes from the user, never from input
        Assert.Equal(1, _unitOfWork.SaveCount);
    }

    [Fact]
    public async Task An_unknown_category_is_invalid()
    {
        var userId = Guid.NewGuid();
        _sellers.AddApproved(userId, "Clay Studio");

        var result = await _service.CreateAsync(userId, Mug() with { CategoryId = Guid.NewGuid() }, None);

        Assert.Equal(ServiceError.Invalid, result.Error);
    }

    [Fact]
    public async Task Invalid_values_are_reported_as_invalid_not_thrown()
    {
        var userId = Guid.NewGuid();
        _sellers.AddApproved(userId, "Clay Studio");

        var result = await _service.CreateAsync(userId, Mug(price: 0m), None);

        Assert.Equal(ServiceError.Invalid, result.Error);
        Assert.Equal(0, _unitOfWork.SaveCount);
    }

    [Fact]
    public async Task A_seller_cannot_change_another_sellers_product()
    {
        var ownerId = Guid.NewGuid();
        var ownerShop = _sellers.AddApproved(ownerId, "Clay Studio");
        var product = Product.Create(ownerShop.Id, Ceramics, "Stoneware mug", "", 18m, 5);
        _products.Add(product);
        var intruderId = Guid.NewGuid();
        _sellers.AddApproved(intruderId, "Other Shop");

        var update = await _service.UpdateAsync(intruderId, product.Id, Mug(price: 1m), None);
        var hide = await _service.SetActiveAsync(intruderId, product.Id, false, None);
        var read = await _service.GetAsync(intruderId, product.Id, None);

        Assert.Equal(ServiceError.NotFound, update.Error); // 404, not 403: don't confirm the id exists
        Assert.Equal(ServiceError.NotFound, hide.Error);
        Assert.Equal(ServiceError.NotFound, read.Error);
        Assert.Equal(18m, product.Price);
        Assert.True(product.IsActive);
        Assert.Equal(0, _unitOfWork.SaveCount);
    }

    [Fact]
    public async Task The_owner_can_hide_their_product()
    {
        var userId = Guid.NewGuid();
        var shop = _sellers.AddApproved(userId, "Clay Studio");
        var product = Product.Create(shop.Id, Ceramics, "Stoneware mug", "", 18m, 5);
        _products.Add(product);

        var result = await _service.SetActiveAsync(userId, product.Id, false, None);

        Assert.True(result.Succeeded);
        Assert.False(product.IsActive);
    }
}
