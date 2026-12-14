# Seller onboarding

## What

A customer applies to open a shop. An admin approves the application (the user's role becomes `Seller`) or rejects it with a reason. A rejected applicant can edit the details and resubmit.

```
Customer --apply--> Pending --approve--> Approved (user role: Seller)
                       |
                       +--reject(reason)--> Rejected --resubmit--> Pending
```

## Where the code is

| Layer | File | What it does |
|---|---|---|
| Domain | `src/Marketplace.Domain/Sellers/Seller.cs` | The state machine above. `Approve`/`Reject` only work on Pending; `Resubmit` only on Rejected. Validates name/description lengths. |
| Application | `src/Marketplace.Application/Sellers/SellerOnboardingService.cs` | Use cases: apply, get mine, list, approve, reject. Checks rules that need the database (unique shop name, current role). Returns `OnboardingResult` instead of throwing. |
| Application | `src/Marketplace.Application/Persistence/IUnitOfWork.cs` | One `SaveChangesAsync` for all changes. Approval updates the seller row **and** the user's role in one transaction. |
| Infrastructure | `src/Marketplace.Infrastructure/Sellers/SqlSellerRepository.cs` | EF Core queries, including a join to Users for the admin list. |
| Infrastructure | `MarketplaceDbContext` + migration `AddSellers` | `Sellers` table, FK to Users, unique `UserId`, unique `ShopName`, index on `Status`. |
| API | `Controllers/SellersController.cs` | `POST /api/sellers/applications`, `GET /api/sellers/applications/me` (any signed-in user). |
| API | `Controllers/AdminController.cs` | `GET /api/admin/seller-applications?status=Pending`, `POST .../{id}/approve`, `POST .../{id}/reject` (Admin only). |
| API | `Extensions/OnboardingResultExtensions.cs` | Maps results to 400 / 404 / 409 in one place. |
| Angular | `sellers/become-seller/` | Apply, see status, see rejection reason, resubmit. |
| Angular | `admin/seller-applications/` | Admin review screen with status filters, approve and reject-with-reason. |

## Design choices worth understanding

- **The user id always comes from the JWT** (`User.GetUserId()`), never from the request body. Otherwise anyone could apply on behalf of someone else.
- **Shop names are unique ignoring case**, enforced twice: a friendly 409 check in the service and a unique index in SQL Server (the real guarantee if two requests race).
- **Status is stored as text** (`Pending`, not `0`) so the table is readable in SSMS and enum reordering can never corrupt data.
- **Result objects instead of exceptions** for expected outcomes (duplicate name, wrong state). Exceptions are for bugs.
- **Role change needs a new token.** The JWT is issued at sign-in, so an approved seller must sign in again to get `role: Seller`. The Angular page offers a "Sign in again" button. Refresh tokens (future step) will remove this friction.

## SQL to try in SSMS

```sql
-- Applications with applicant email, newest first
SELECT s.ShopName, u.Email, s.Status, s.AppliedAt, s.ReviewedAt
FROM Sellers s JOIN Users u ON u.Id = s.UserId
ORDER BY s.AppliedAt DESC;

-- How many applications per status
SELECT Status, COUNT(*) AS Total FROM Sellers GROUP BY Status;
```

## Testing

`dev-setup.cmd` runs the full flow against the real API: apply, duplicate blocked, customer cannot approve (403), admin approves, role becomes Seller after re-login, duplicate shop name in different case blocked, reject requires a reason, resubmit after rejection. Test accounts are named `smoketest-...@marketlane.local`.
