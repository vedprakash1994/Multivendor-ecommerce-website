using Marketplace.Application.Authentication;
using Marketplace.Application.Persistence;
using Marketplace.Domain.Sellers;
using Marketplace.Domain.Users;

namespace Marketplace.Application.Sellers;

public sealed record SellerApplicationView(
    Guid Id, Guid UserId, string Email, string ShopName, string Description, string Status,
    string? RejectionReason, DateTimeOffset AppliedAt, DateTimeOffset? ReviewedAt);

public enum OnboardingError { None, Invalid, NotFound, Forbidden, Conflict }

public sealed record OnboardingResult(SellerApplicationView? Application, OnboardingError Error, string? Message)
{
    public static OnboardingResult Ok(SellerApplicationView application) => new(application, OnboardingError.None, null);
    public static OnboardingResult Fail(OnboardingError error, string message) => new(null, error, message);
}

/// <summary>
/// Use cases for opening a shop: a customer applies, an admin approves or rejects.
/// Business rules live in the Seller entity; this service loads data, checks
/// cross-entity rules (unique shop name, user's current role) and saves once.
/// </summary>
public sealed class SellerOnboardingService(ISellerRepository sellers, IUserRepository users, IUnitOfWork unitOfWork)
{
    public async Task<OnboardingResult> ApplyAsync(Guid userId, string shopName, string description, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(userId, cancellationToken);
        if (user is null) return OnboardingResult.Fail(OnboardingError.NotFound, "Your account was not found.");
        if (user.Role != Roles.Customer)
            return OnboardingResult.Fail(OnboardingError.Conflict, $"A {user.Role} account cannot apply to open a shop.");

        var existing = await sellers.FindByUserIdAsync(userId, cancellationToken);
        if (existing is not null && existing.Status != SellerStatus.Rejected)
            return OnboardingResult.Fail(OnboardingError.Conflict, $"You already have an application that is {existing.Status}.");

        if (await sellers.ShopNameTakenAsync(shopName?.Trim() ?? string.Empty, existing?.Id, cancellationToken))
            return OnboardingResult.Fail(OnboardingError.Conflict, "That shop name is already taken.");

        Seller seller;
        try
        {
            if (existing is null)
            {
                seller = Seller.Apply(userId, shopName!, description);
                sellers.Add(seller);
            }
            else
            {
                existing.Resubmit(shopName!, description);
                seller = existing;
            }
        }
        catch (ArgumentException exception)
        {
            return OnboardingResult.Fail(OnboardingError.Invalid, CleanMessage(exception));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return OnboardingResult.Ok(ToView(seller, user.Email));
    }

    public async Task<SellerApplicationView?> GetForUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var seller = await sellers.FindByUserIdAsync(userId, cancellationToken);
        if (seller is null) return null;
        var user = await users.FindByIdAsync(userId, cancellationToken);
        return ToView(seller, user?.Email ?? string.Empty);
    }

    public Task<IReadOnlyList<SellerApplicationView>> ListAsync(SellerStatus? status, CancellationToken cancellationToken) =>
        sellers.ListAsync(status, cancellationToken);

    public async Task<OnboardingResult> ApproveAsync(Guid sellerId, Guid adminId, CancellationToken cancellationToken)
    {
        var seller = await sellers.FindByIdAsync(sellerId, cancellationToken);
        if (seller is null) return OnboardingResult.Fail(OnboardingError.NotFound, "Application not found.");
        var user = await users.FindByIdAsync(seller.UserId, cancellationToken);
        if (user is null) return OnboardingResult.Fail(OnboardingError.NotFound, "The applicant's account no longer exists.");

        try
        {
            seller.Approve(adminId);
            user.ChangeRole(Roles.Seller);
        }
        catch (InvalidOperationException exception)
        {
            return OnboardingResult.Fail(OnboardingError.Conflict, exception.Message);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return OnboardingResult.Ok(ToView(seller, user.Email));
    }

    public async Task<OnboardingResult> RejectAsync(Guid sellerId, Guid adminId, string reason, CancellationToken cancellationToken)
    {
        var seller = await sellers.FindByIdAsync(sellerId, cancellationToken);
        if (seller is null) return OnboardingResult.Fail(OnboardingError.NotFound, "Application not found.");

        try
        {
            seller.Reject(adminId, reason);
        }
        catch (InvalidOperationException exception)
        {
            return OnboardingResult.Fail(OnboardingError.Conflict, exception.Message);
        }
        catch (ArgumentException exception)
        {
            return OnboardingResult.Fail(OnboardingError.Invalid, CleanMessage(exception));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        var user = await users.FindByIdAsync(seller.UserId, cancellationToken);
        return OnboardingResult.Ok(ToView(seller, user?.Email ?? string.Empty));
    }

    private static SellerApplicationView ToView(Seller seller, string email) =>
        new(seller.Id, seller.UserId, email, seller.ShopName, seller.Description, seller.Status.ToString(),
            seller.RejectionReason, seller.AppliedAt, seller.ReviewedAt);

    // ArgumentException appends " (Parameter 'x')"; users should not see that.
    private static string CleanMessage(ArgumentException exception) =>
        exception.ParamName is null ? exception.Message : exception.Message.Replace($" (Parameter '{exception.ParamName}')", string.Empty);
}
