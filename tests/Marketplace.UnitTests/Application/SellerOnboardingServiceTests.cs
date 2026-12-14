using Marketplace.Application.Sellers;
using Marketplace.Domain.Sellers;
using Marketplace.Domain.Users;
using Marketplace.UnitTests.Fakes;

namespace Marketplace.UnitTests.Application;

public sealed class SellerOnboardingServiceTests
{
    private readonly FakeUserRepository _users = new();
    private readonly FakeSellerRepository _sellers = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly SellerOnboardingService _service;
    private static readonly CancellationToken None = CancellationToken.None;

    public SellerOnboardingServiceTests() => _service = new SellerOnboardingService(_sellers, _users, _unitOfWork);

    [Fact]
    public async Task A_customer_can_apply()
    {
        var customer = _users.AddUser("maker@example.com");

        var result = await _service.ApplyAsync(customer.Id, "Clay Studio", "Mugs", None);

        Assert.Equal(OnboardingError.None, result.Error);
        Assert.Equal("Pending", result.Application!.Status);
        Assert.Single(_sellers.Sellers);
        Assert.Equal(1, _unitOfWork.SaveCount);
    }

    [Theory]
    [InlineData(Roles.Seller)]
    [InlineData(Roles.Admin)]
    public async Task Only_customers_can_apply(string role)
    {
        var user = _users.AddUser("someone@example.com", role);

        var result = await _service.ApplyAsync(user.Id, "Clay Studio", "", None);

        Assert.Equal(OnboardingError.Conflict, result.Error);
        Assert.Equal(0, _unitOfWork.SaveCount);
    }

    [Fact]
    public async Task A_second_application_is_blocked_while_one_is_pending()
    {
        var customer = _users.AddUser("maker@example.com");
        await _service.ApplyAsync(customer.Id, "Clay Studio", "", None);

        var result = await _service.ApplyAsync(customer.Id, "Another Studio", "", None);

        Assert.Equal(OnboardingError.Conflict, result.Error);
        Assert.Single(_sellers.Sellers);
    }

    [Fact]
    public async Task Shop_names_are_unique_ignoring_case()
    {
        _sellers.AddApproved(Guid.NewGuid(), "Clay Studio");
        var customer = _users.AddUser("maker@example.com");

        var result = await _service.ApplyAsync(customer.Id, "CLAY STUDIO", "", None);

        Assert.Equal(OnboardingError.Conflict, result.Error);
    }

    [Fact]
    public async Task Invalid_details_are_reported_without_the_parameter_name()
    {
        var customer = _users.AddUser("maker@example.com");

        var result = await _service.ApplyAsync(customer.Id, "ab", "", None);

        Assert.Equal(OnboardingError.Invalid, result.Error);
        Assert.DoesNotContain("Parameter", result.Message);
    }

    [Fact]
    public async Task Approving_makes_the_user_a_seller_in_one_save()
    {
        var customer = _users.AddUser("maker@example.com");
        var applied = await _service.ApplyAsync(customer.Id, "Clay Studio", "", None);

        var result = await _service.ApproveAsync(applied.Application!.Id, adminId: Guid.NewGuid(), None);

        Assert.Equal(OnboardingError.None, result.Error);
        Assert.Equal(Roles.Seller, customer.Role);
        Assert.Equal(SellerStatus.Approved, _sellers.Sellers.Single().Status);
        Assert.Equal(2, _unitOfWork.SaveCount); // one for apply, ONE for approve (seller + role together)
    }

    [Fact]
    public async Task Approving_an_unknown_application_is_not_found() =>
        Assert.Equal(OnboardingError.NotFound, (await _service.ApproveAsync(Guid.NewGuid(), Guid.NewGuid(), None)).Error);

    [Fact]
    public async Task Rejected_applicant_can_resubmit_with_the_same_shop_name()
    {
        var customer = _users.AddUser("maker@example.com");
        var applied = await _service.ApplyAsync(customer.Id, "Clay Studio", "", None);
        await _service.RejectAsync(applied.Application!.Id, Guid.NewGuid(), "Add a description.", None);

        var result = await _service.ApplyAsync(customer.Id, "Clay Studio", "Hand-thrown mugs.", None);

        Assert.Equal(OnboardingError.None, result.Error);
        Assert.Equal("Pending", result.Application!.Status);
        Assert.Single(_sellers.Sellers); // same application updated, not a new one
    }
}
