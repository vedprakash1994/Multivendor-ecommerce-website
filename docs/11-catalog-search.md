# Categories, server-side search, filters and paging

## What

- 8 categories (seeded). Every product has exactly one; existing products moved to "Other".
- `GET /api/categories` returns categories with the number of visible products.
- `GET /api/products` searches, filters, sorts and pages **in SQL Server** and returns
  `{ items, page, pageSize, totalCount, totalPages }`.

| Parameter | Example | Notes |
|---|---|---|
| `search` | `ceramic` | Product name, description or shop name. Max 100 characters. |
| `categoryId` | GUID | One category. |
| `minPrice`, `maxPrice` | `10`, `50` | `minPrice > maxPrice` gives 400. |
| `inStock` | `true` | Only products with stock above 0. |
| `sort` | `name`, `price_asc`, `price_desc`, `newest` | Anything else gives 400. |
| `page`, `pageSize` | `2`, `12` | `pageSize` 1–48. |

## Why server-side?

Before this step Angular downloaded every product and filtered in the browser. That breaks with thousands of products. Now only one page travels over the network, and SQL Server does the work it is good at.

## How the query is built

`SqlProductRepository.SearchCatalogAsync` starts with a base query (active products of approved shops, joined to Sellers and Categories) and **adds a `Where` only for filters that were sent**. EF Core turns it into one parameterised SQL statement:

```sql
SELECT ... FROM Products p
JOIN Sellers s ON s.Id = p.SellerId
JOIN Categories c ON c.Id = p.CategoryId
WHERE p.IsActive = 1 AND s.Status = N'Approved'
  AND (p.Name LIKE @search ESCAPE N'\' OR p.Description LIKE @search ESCAPE N'\' OR s.ShopName LIKE @search ESCAPE N'\')
  AND p.CategoryId = @categoryId
ORDER BY p.Price DESC, p.Name, p.Id
OFFSET @skip ROWS FETCH NEXT @take ROWS ONLY;
```

Important details:
- **Parameters, not string concatenation**, so `' OR 1=1 --` is just text to search for (the setup script tests this).
- **A second `COUNT(*)` query** gives `totalCount` for "Page 2 of 4".
- **The sort always ends with `Id`**. Without a unique last column, rows with equal prices can swap between pages, and a product could appear twice or never.
- **Indexes** `(IsActive, CategoryId)` and `(IsActive, Price)` support the most common filters. `LIKE '%text%'` cannot use an index (leading wildcard); for large catalogs the next step would be SQL Server Full-Text Search.

## Angular: the URL is the state

`home.component.ts` reads filters from the URL (`?search=mug&sort=price_asc&page=2`), and changing a filter updates the URL. Benefits: links can be shared and bookmarked, Back/Forward work, and a refresh keeps the filters. `switchMap` cancels an old request when a new one starts, so fast typing never shows stale results.

## SQL to try in SSMS

```sql
-- Page 2 with 5 products per page, most expensive first
SELECT p.Name, s.ShopName, c.Name AS Category, p.Price
FROM Products p
JOIN Sellers s ON s.Id = p.SellerId
JOIN Categories c ON c.Id = p.CategoryId
WHERE p.IsActive = 1 AND s.Status = 'Approved'
ORDER BY p.Price DESC, p.Id
OFFSET 5 ROWS FETCH NEXT 5 ROWS ONLY;

-- Products per category, including empty categories (LEFT JOIN)
SELECT c.Name, COUNT(p.Id) AS Products
FROM Categories c
LEFT JOIN Products p ON p.CategoryId = c.Id AND p.IsActive = 1
GROUP BY c.Name, c.SortOrder
ORDER BY c.SortOrder;

-- Rank products by price inside each category (window function)
SELECT c.Name AS Category, p.Name, p.Price,
       RANK() OVER (PARTITION BY p.CategoryId ORDER BY p.Price DESC) AS PriceRank
FROM Products p JOIN Categories c ON c.Id = p.CategoryId;
```
