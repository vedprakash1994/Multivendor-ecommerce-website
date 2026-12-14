using Marketplace.Domain.Sellers;

namespace Marketplace.Application.Sellers;

public interface ISellerRepository
{
    Task<Seller?> FindByIdAsync(Guid sellerId, CancellationToken cancellationToken);
    Task<Seller?> FindByUserIdAsync(Guid userId, CancellationToken cancellationToken);
    Task<bool> ShopNameTakenAsync(string shopName, Guid? exceptSellerId, CancellationToken cancellationToken);
    Task<IReadOnlyList<SellerApplicationView>> ListAsync(SellerStatus? status, CancellationToken cancellationToken);
    void Add(Seller seller);
}
