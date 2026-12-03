# 4. SQL Server, EF Core, and migrations

## SQL concepts and why they fit

- **Relational tables:** products and users are rows with typed columns. Future orders will have an order header, seller-order groups, and order lines.
- **Primary keys:** stable IDs identify rows (`Id`).
- **Unique constraints:** unique user email prevents duplicate accounts even when requests race.
- **Foreign keys:** future order lines should reference products; seller/customer IDs should reference accounts when those aggregates are modeled relationally.
- **Indexes:** accelerate common filters such as active catalog and seller product lists. Add indexes from measured query patterns; every index costs storage and slows writes.
- **Transactions:** group order header, seller groups, stock changes, and outbox record into one atomic checkout transaction.
- **Normalization and snapshots:** store each product once; snapshot name and unit price on order lines so later edits do not rewrite purchase history.
- **Parameterized queries:** EF LINQ parameterizes values. Never concatenate user search text into SQL.
- **Types:** use `decimal(18,2)` for prices, UTC-capable timestamps, and bounded text lengths for emails and names.

## Current schema

`MarketplaceDbContext` maps:

- `Products`: seller ID, name, price, stock, active state; catalog/seller indexes; two demo seed rows.
- `Users`: email, password hash, role; unique email index.
- `__EFMigrationsHistory`: EF Core's record of applied schema versions.

Order domain classes are examples and are not yet persisted.

## Docker and SQL Server

`compose.yaml` runs Microsoft's SQL Server 2022 Linux image and RabbitMQ's management image. Named volumes preserve database and broker data when containers are recreated. SQL Server uses Developer edition for local learning; use a properly licensed edition in production. Compose reads `.env`; the API reads its own environment. These are separate configuration processes.

## EF Core: what, why, when, where

EF Core maps .NET entities to relational tables and translates LINQ into SQL. Repositories in Infrastructure keep persistence details out of Application. Catalog queries use `AsNoTracking` because they are read-only.

Schema changes are migrations, not `EnsureCreated`. A migration records a model change in source control and applies it incrementally. The initial migration is under `src/Marketplace.Infrastructure/Persistence/Migrations`.

When a model or mapping changes:

```powershell
$env:ConnectionStrings__MarketplaceDb = "<your local connection string>"
dotnet tool restore
dotnet ef migrations add DescribeTheChange --project src/Marketplace.Infrastructure --startup-project src/Marketplace.Api
dotnet ef database update --project src/Marketplace.Infrastructure --startup-project src/Marketplace.Api
```

Review and commit generated migration and model snapshot. Production deployments should use reviewed migration scripts/bundles and a schema deployment identity; the normal API identity should not need broad schema permissions.

## Data and secrets

The SA account is for local development. Never commit `.env` or a real connection string. Deployed environments should use least-privilege access, TLS, backups, and a secret store. `docker compose down` preserves named volumes; removing volumes deletes local SQL and RabbitMQ state.
