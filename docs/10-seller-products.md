# Seller product management and ownership checks

## What

An approved seller adds, edits, hides and shows the products of **their own** shop at `/seller/products`. The public catalog (`GET /api/products`) shows only active products of approved shops, with the shop name.

## The most important rule: ownership (preventing IDOR)

**IDOR** (Insecure Direct Object Reference, also called **BOLA**, OWASP API Security #1) is when a user changes an id in a URL and reaches someone else's data, e.g. seller B calling `PUT /api/seller/products/{seller A's product id}`.

This project stops it in three layers:

1. **Policy:** `[Authorize(Policy = Policies.SellerOnly)]` lets only sellers in.
2. **Identity from the token:** the API finds the seller's shop from the JWT `sub` claim (`User.GetUserId()` → `FindByUserIdAsync`). The client never sends a seller id.
3. **Owner in the query:** `FindForSellerAsync(productId, sellerId)` loads a product with `WHERE Id = @id AND SellerId = @sellerId`. Another shop's product simply is not found.

Another seller's product returns **404, not 403**. A 403 would confirm "this id exists but isn't yours", which leaks information.

The setup script proves it: a second seller gets 404 for read, edit and hide on the first seller's product, and nobody can edit a demo shop's product.

## Where the code is

| Layer | File |
|---|---|
| Domain | `src/Marketplace.Domain/Products/Product.cs`: validation (name length, price > 0 with max 2 decimals, stock 0–100,000), `UpdateDetails`, `Activate`/`Deactivate`, `RowVersion` |
| Application | `src/Marketplace.Application/Products/SellerProducts/SellerProductService.cs`: use cases, ownership via approved shop |
| Application | `src/Marketplace.Application/Common/ServiceResult.cs`: generic result type (reusable by future features) |
| Infrastructure | `src/Marketplace.Infrastructure/Products/SqlProductRepository.cs`: catalog join with Sellers, owner-filtered queries |
| Database | migration `AddSellerProducts`: `Description`, `RowVersion`, demo shops, FK `Products.SellerId → Sellers.Id` |
| API | `src/Marketplace.Api/Controllers/SellerProductsController.cs`: `GET/POST /api/seller/products`, `GET/PUT /{id}`, `POST /{id}/activate`, `POST /{id}/deactivate` |
| Angular | `marketplace-web/src/app/seller/products/`: dashboard with add/edit form and show/hide |

## Other design choices

- **Hide instead of delete.** Orders will reference products, so products are deactivated, not deleted. A hidden product disappears from the catalog but keeps its history.
- **RowVersion (optimistic concurrency).** SQL Server changes this value on every update. When checkout reduces stock, two buyers saving the same product at the same moment cannot both succeed, so stock cannot be oversold.
- **Demo shops.** The two demo products now belong to real approved shops (Northside Roastery and Clay & Kiln Studio). Their accounts cannot sign in: the stored password hash is deliberately invalid.
- **Validation twice.** The API checks request shape (`[Range]`, `[StringLength]`) for fast 400s; the domain enforces the real rules (for example "max 2 decimal places") so no caller can bypass them.

## SQL to try in SSMS

```sql
-- Catalog as the API builds it
SELECT p.Name, s.ShopName, p.Price, p.StockQuantity
FROM Products p JOIN Sellers s ON s.Id = p.SellerId
WHERE p.IsActive = 1 AND s.Status = 'Approved'
ORDER BY p.Name;

-- Products and stock value per shop (GROUP BY practice)
SELECT s.ShopName, COUNT(*) AS Products, SUM(p.Price * p.StockQuantity) AS StockValue
FROM Products p JOIN Sellers s ON s.Id = p.SellerId
GROUP BY s.ShopName
ORDER BY StockValue DESC;
```
