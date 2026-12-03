using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Marketplace.Infrastructure.Persistence;

public sealed class MarketplaceDbContextFactory : IDesignTimeDbContextFactory<MarketplaceDbContext>
{
    public MarketplaceDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__MarketplaceDb")
            ?? throw new InvalidOperationException("Set ConnectionStrings__MarketplaceDb before running EF tooling.");
        var options = new DbContextOptionsBuilder<MarketplaceDbContext>().UseSqlServer(connectionString).Options;
        return new MarketplaceDbContext(options);
    }
}
