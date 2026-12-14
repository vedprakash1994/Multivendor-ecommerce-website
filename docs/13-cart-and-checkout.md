# Cart, checkout and split orders

## The flow

1. A signed-in user clicks **Add to cart** → `PUT /api/cart/items/{productId}` `{ quantity }`.
2. `/cart` shows the cart grouped by shop, with current prices and problems ("Only 1 left").
3. **Place order** → `POST /api/orders` (no body).
4. The order is split into one **seller order** per shop. Customers see `/orders`; sellers see only their part at `/seller/orders` and mark it shipped.

## Security rules

- **Checkout has no request body.** Items and quantities come from the server-side cart, prices from the database at checkout time. A tampered request cannot change what is paid. (Integration test: a price change after adding to cart is charged at the new price.)
- **Ownership everywhere:** cart and order URLs contain no user id (it comes from the JWT); another customer's order id → 404; a seller can only list and ship their own part (another shop's part → 404).
- **A seller cannot buy from their own shop** (would allow fake sales).

## One transaction, and no overselling

`CheckoutService.PlaceOrderAsync` re-checks every cart line (still active? shop approved? enough stock?), then **reduces stock, creates the order and empties the cart, saved in one `SaveChangesAsync`**: all or nothing.

The danger is two customers buying the last item at the same moment. Both read `stock = 1`, both subtract 1, both save → stock −1 and two orders for one vase. The fix is **optimistic concurrency** with the `RowVersion` column added in Step 3:

```sql
UPDATE Products SET StockQuantity = 0 WHERE Id = @id AND RowVersion = @versionWeRead
```

The second save matches 0 rows, EF Core throws `DbUpdateConcurrencyException`, our unit of work turns it into `ConcurrencyConflictException`, and the customer gets **409 "Stock changed while you were checking out"**. Nothing of the losing request is saved.

### A real bug the tests caught

The first version loaded products with a query that had `AsNoTracking()` on the **Sellers** join. In EF Core, `AsNoTracking` anywhere in a query switches tracking off for the **whole** query, so stock changes were silently not saved and the RowVersion check never ran. The integration test `Two_customers_racing_for_the_last_item_cannot_both_win` failed (both customers got 201) and `Checkout_splits_the_order...` showed stock still 5. Unit tests with fakes could not catch this; only a test against the real database could. Rule: **queries that load entities you will change must be tracked.**

## Snapshots

`OrderLine` copies product name and unit price. If the seller later renames or reprices the product, past orders still show what was actually bought.

## Database

| Table | Notes |
|---|---|
| `CartItems` | unique `(UserId, ProductId)`: one line per product |
| `Orders` | `OrderNumber` unique (e.g. `ML-20261214-3F9A2C`), index `(CustomerId, CreatedAt)` |
| `SellerOrders` | one per shop per order; `Status` Placed/Shipped; index `(SellerId, Status)` |
| `OrderLine` | name/price snapshot (singular: EF names a table after its DbSet, and order lines have none), FK to Products with `Restrict` (products are hidden, never deleted) |

## RabbitMQ: one queue per message type

Before this step every message went to the `account-registered` queue, so an order event would have been read as an account event. Now `MessageQueues.For<T>()` names queues by convention (`marketplace.account-registered`, `marketplace.order-placed`), and consumers share one base class, `RabbitMqConsumer<T>`, which handles connect, reconnect, JSON, ack and nack. `OrderPlacedConsumer` logs a notification per seller (a real system would send emails).

Publishing is **best effort**: the order is already saved, so a broker outage is logged instead of failing checkout. The production-grade fix is the **transactional outbox**: save the event in an `OutboxMessages` table in the same transaction as the order, and let a background worker publish it. This is a good next step.

## SQL to try in SSMS

```sql
-- Sales per shop (shipped vs waiting)
SELECT s.ShopName, so.Status, COUNT(*) AS Orders, SUM(so.Subtotal) AS Revenue
FROM SellerOrders so JOIN Sellers s ON s.Id = so.SellerId
GROUP BY s.ShopName, so.Status
ORDER BY Revenue DESC;

-- Best-selling products
SELECT TOP 10 ol.ProductName, SUM(ol.Quantity) AS UnitsSold, SUM(ol.LineTotal) AS Revenue
FROM OrderLine ol
GROUP BY ol.ProductId, ol.ProductName
ORDER BY UnitsSold DESC;

-- Each customer's running total of spending (window function)
SELECT u.Email, o.OrderNumber, o.Total,
       SUM(o.Total) OVER (PARTITION BY o.CustomerId ORDER BY o.CreatedAt) AS RunningTotal
FROM Orders o JOIN Users u ON u.Id = o.CustomerId;
```
