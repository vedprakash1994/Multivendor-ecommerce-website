# Roles and authorization policies

## What

Every user has exactly one role: `Customer`, `Seller` or `Admin`.

- **Authentication** answers "who are you?" (the JWT proves it).
- **Authorization** answers "what are you allowed to do?" (roles, policies, and later ownership checks).

## Why

A marketplace has three very different kinds of user. Customers buy, sellers manage their own shop and products, and admins approve sellers. Each API endpoint must say clearly which of them may call it.

## How it works in this project

| Piece | Location | Purpose |
|---|---|---|
| `Roles` constants | `src/Marketplace.Domain/Users/Roles.cs` | The only place role names are spelled. |
| `MarketplaceUser.ChangeRole` | `src/Marketplace.Domain/Users/MarketplaceUser.cs` | Rejects unknown role names. |
| `Policies` | `src/Marketplace.Api/Authorization/Policies.cs` | Named policies `SellerOnly` and `AdminOnly`. |
| Policy registration | `Program.cs` → `AddAuthorizationBuilder().AddMarketplacePolicies()` | Makes the policies available. |
| `AdminController` | `src/Marketplace.Api/Controllers/AdminController.cs` | First admin-only endpoint: `GET /api/admin/users`. |
| `DevelopmentAdminSeeder` | `src/Marketplace.Api/Development/DevelopmentAdminSeeder.cs` | Creates a local admin in Development only. |
| `roleGuard`, `Roles` | `marketplace-web/src/app/auth/` | Angular route guard and role helpers on `AuthService`. |

The JWT carries a `role` claim. `Program.cs` sets `RoleClaimType = "role"`, so `RequireRole(...)` reads that claim.

## When to use what

- `[Authorize]`: any signed-in user.
- `[Authorize(Policy = Policies.SellerOnly)]`: only sellers.
- `[Authorize(Policy = Policies.AdminOnly)]`: only admins.
- **Ownership checks** (coming in the seller-products step): a role says *what kind* of user you are, not *which* records are yours. A seller endpoint must also filter by the signed-in seller's ID.

Angular guards only hide pages. The API is the real security boundary.

## 401 vs 403

- **401 Unauthorized**: no token, or the token is invalid or expired.
- **403 Forbidden**: valid token, wrong role.

## Local development admin

Set these with User Secrets (recommended) from the repository root:

```powershell
dotnet user-secrets init --project src/Marketplace.Api
dotnet user-secrets set "DevSeed:AdminEmail" "admin@marketlane.local" --project src/Marketplace.Api
dotnet user-secrets set "DevSeed:AdminPassword" "<a strong password of 12+ characters>" --project src/Marketplace.Api
```

On the next `dotnet run` in Development, the API creates the admin if that email is not taken. It never runs in other environments, and it never upgrades an existing account.

## Changing roles

The role column already existed, so this step needed **no migration**. Seller approval (next step) will call `ChangeRole(Roles.Seller)`.
