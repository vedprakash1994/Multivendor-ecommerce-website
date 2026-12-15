using System.Globalization;
using Marketplace.Application.Common;
using Marketplace.Application.Products.SellerProducts;

namespace Marketplace.Application.Ai.Agents;

/// <summary>What the seller approves: the proposal exactly as it was shown, including the value it was based on.</summary>
public sealed record ApplyActionRequest(string Kind, Guid ProductId, string Before, string After);

/// <summary>
/// Applies a proposal the seller approved. This is plain, deterministic code: no model is involved.
/// It goes through <see cref="SellerProductService"/> (ownership, validation, concurrency) and refuses
/// when the product changed since the proposal was made ("Before" no longer matches), so an old
/// proposal can never overwrite newer data.
/// </summary>
public sealed class SellerAgentActions(SellerProductService products)
{
    public async Task<ServiceResult<SellerProductView>> ApplyAsync(Guid userId, ApplyActionRequest request, CancellationToken cancellationToken)
    {
        var current = await products.GetAsync(userId, request.ProductId, cancellationToken);
        if (!current.Succeeded) return current;
        var product = current.Value!;
        var input = new SellerProductInput(product.CategoryId, product.Name, product.Description, product.Price, product.StockQuantity);

        switch (request.Kind)
        {
            case ActionKinds.SetStock:
                if (request.Before != product.StockQuantity.ToString(CultureInfo.InvariantCulture)) return Changed(product.Name);
                if (!int.TryParse(request.After, NumberStyles.None, CultureInfo.InvariantCulture, out var stock)) return Invalid();
                return await products.UpdateAsync(userId, product.Id, input with { StockQuantity = stock }, cancellationToken);
            case ActionKinds.SetPrice:
                if (request.Before != product.Price.ToString("0.00", CultureInfo.InvariantCulture)) return Changed(product.Name);
                if (!decimal.TryParse(request.After, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var price)) return Invalid();
                return await products.UpdateAsync(userId, product.Id, input with { Price = price }, cancellationToken);
            case ActionKinds.Hide or ActionKinds.Show:
                if (request.Before != (product.IsActive ? "visible" : "hidden")) return Changed(product.Name);
                return await products.SetActiveAsync(userId, product.Id, request.Kind == ActionKinds.Show, cancellationToken);
            default:
                return Invalid();
        }
    }

    private static ServiceResult<SellerProductView> Changed(string name) =>
        ServiceResult<SellerProductView>.Fail(ServiceError.Conflict, $"{name} changed after this was proposed. Ask the assistant again.");

    private static ServiceResult<SellerProductView> Invalid() =>
        ServiceResult<SellerProductView>.Fail(ServiceError.Invalid, "This proposal is not valid.");
}
