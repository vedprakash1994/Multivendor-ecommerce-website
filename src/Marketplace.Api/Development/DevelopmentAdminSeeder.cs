using Marketplace.Application.Authentication;
using Marketplace.Domain.Users;

namespace Marketplace.Api.Development;

/// <summary>
/// Creates one Admin account for local development only, so you can test admin
/// screens without editing the database by hand. Credentials come from configuration
/// (User Secrets or environment variables), never from tracked files.
/// </summary>
public static class DevelopmentAdminSeeder
{
    public static async Task SeedDevelopmentAdminAsync(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment()) return;

        var logger = app.Logger;
        var email = app.Configuration["DevSeed:AdminEmail"];
        var password = app.Configuration["DevSeed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogInformation("No development admin configured. Set DevSeed:AdminEmail and DevSeed:AdminPassword to create one.");
            return;
        }
        if (password.Length < 12)
        {
            logger.LogWarning("Development admin was not created: DevSeed:AdminPassword must be at least 12 characters.");
            return;
        }

        try
        {
            await using var scope = app.Services.CreateAsyncScope();
            var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

            var existing = await users.FindByEmailAsync(email.Trim(), CancellationToken.None);
            if (existing is not null)
            {
                if (existing.Role != Roles.Admin)
                    logger.LogWarning("Development admin email {Email} already belongs to a {Role} account; it was not changed.", existing.Email, existing.Role);
                else
                    logger.LogInformation("Development admin {Email} already exists.", existing.Email);
                return;
            }

            var admin = MarketplaceUser.Create(email);
            admin.ChangeRole(Roles.Admin);
            admin.SetPasswordHash(hasher.Hash(admin, password));
            if (await users.AddAsync(admin, CancellationToken.None))
                logger.LogInformation("Created development admin {Email}.", admin.Email);
        }
        catch (Exception exception)
        {
            // Usually means the database is not running or migrations were not applied yet.
            logger.LogWarning(exception, "Could not create the development admin. Is SQL Server running and the schema up to date?");
        }
    }
}
