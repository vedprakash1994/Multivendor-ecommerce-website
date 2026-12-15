# Marketlane — multi-vendor e-commerce starter

Marketlane is a learning project for a marketplace where customers browse independent sellers, create accounts, and eventually place orders that are fulfilled by the sellers who own those products. It uses a layered ASP.NET Core solution with an Angular storefront.

## Implemented

- Separate sign-in and registration pages, each with its own component, HTML template, and SCSS.
- ASP.NET Core JWT registration and login; password hashes are stored, never plaintext passwords.
- Protected account endpoint and Angular route guard/interceptor.
- Customer, Seller, and Admin roles with named authorization policies, an admin-only users endpoint, a Development-only admin seed, and an Angular role guard.
- Seller onboarding: customers apply to open a shop, admins approve or reject with a reason, rejected applicants can resubmit; Angular "Open your shop" and admin review pages.
- Seller product management with ownership checks (a seller can only see and change their own products; others get 404), hide/show instead of delete, shop names in the catalog, and two demo shops.
- Product categories and server-side catalog search: text search across products and shops, category/price/stock filters, sorting, and paging (OFFSET/FETCH), with filters kept in the Angular URL.
- Automated tests: xUnit unit tests (domain rules, services with fakes) and API integration tests (WebApplicationFactory against a separate SQL Server test database). Run with `dotnet test --solution Marketplace.sln`.
- Server-side cart and checkout: orders split per shop, stock reserved in one transaction with optimistic concurrency (no overselling), customer order history, seller "orders to ship" with mark-as-shipped, and an OrderPlaced event on its own RabbitMQ queue.
- AI product description writer for sellers: Microsoft.Extensions.AI `IChatClient` with a local Ollama model (llama3.2:3b in Docker), structured JSON output, prompt-injection fencing, output cleaning, per-user rate limiting, and human review before saving.
- Natural-language search ("cheapest coffee under 20"): the model translates the sentence into catalog filters, code extracts prices and checks every value, and search falls back to plain text when the model is unavailable.
- RAG shopping assistant ("Ask Marketlane"): answers questions from product and help pages using Ollama embeddings (nomic-embed-text) stored in SQL Server, live prices and stock, cited sources, prompt-injection fencing and code checks on every answer. See [docs/17-rag-assistant.md](docs/17-rag-assistant.md).
- Seller operations agent (My shop → Assistant): the model calls tools to read the seller's products, orders and sales, and can only PROPOSE stock, price and visibility changes, which the seller approves one by one. See [docs/18-seller-agent.md](docs/18-seller-agent.md).
- AI evals: a fixed set of 20 search questions and 6 description cases scored against the real model (`run-evals.cmd`), with Markdown/JSON reports in `evals/reports`. Used to measure prompt changes and, later, the switch to Azure OpenAI. See [docs/16-evals.md](docs/16-evals.md).
- SQL Server persistence through EF Core and checked-in migrations.
- SQL Server and RabbitMQ development containers in `compose.yaml`.
- RabbitMQ `AccountRegistered` publisher and background consumer.
- Product and split-order domain models demonstrating OOP and SOLID boundaries.

See the [documentation index](docs/README.md) for requirements, architecture, concepts, code locations, and design choices.

## Prerequisites

- .NET 11 SDK.
- Node.js 22 or newer and npm.
- Docker Desktop running with Linux containers enabled.

## Quick start: one-click setup (Windows)

Double-click `dev-setup.cmd` in the repository root (Docker Desktop must be installed). It:

1. Starts Docker Desktop if needed, creates `.env` with random local passwords if missing, and starts SQL Server and RabbitMQ (bound to 127.0.0.1; picks free ports if the defaults are taken).
2. Updates vulnerable NuGet packages and stores the connection string and RabbitMQ settings in .NET User Secrets, so a plain `dotnet run` works without `$env:` variables.
3. Applies EF Core migrations, builds the API and the Angular app.
4. Starts the API and checks products, admin login, and the 200/403/401 role rules, then stops it.

Results are in `.local-setup/setup-log.txt` (git-ignored). Afterwards, start the API with `dotnet run --project src/Marketplace.Api` and Angular with `npm start` in `marketplace-web`.

## Start on Windows PowerShell (manual steps)

### 1. Set local container credentials

From the repository root:

```powershell
Copy-Item .env.example .env
```

Edit `.env` and replace both sample passwords with strong local development passwords. `.env` is ignored by Git. Docker Compose uses these values to create the local SQL Server and RabbitMQ users.

### 2. Start SQL Server and RabbitMQ

```powershell
docker compose up -d
docker compose ps
```

SQL Server listens on `localhost:1433`. RabbitMQ listens on `localhost:5672`; its management UI is at `http://localhost:15672`.

### 3. Configure the API terminal

Set the same passwords you entered in `.env`. Keep these values in your local shell or .NET User Secrets; do not put them in tracked files.

```powershell
$env:MSSQL_SA_PASSWORD = "<same SQL password from .env>"
$env:ConnectionStrings__MarketplaceDb = "Server=localhost,1433;Database=MarketplaceDb;User Id=sa;Password=$env:MSSQL_SA_PASSWORD;Encrypt=True;TrustServerCertificate=True"
$env:RabbitMq__UserName = "marketlane"
$env:RabbitMq__Password = "<same RabbitMQ password from .env>"
```

The API generates a temporary signing key automatically in Development. It changes when the API restarts, so existing development tokens expire at restart. Production requires a stable signing key from a secret manager.

### 4. Create or update the SQL schema

```powershell
dotnet tool restore
dotnet ef database update --project src/Marketplace.Infrastructure --startup-project src/Marketplace.Api
```

The initial migration creates user and product tables and inserts two demo products. Migrations are explicit; the API does not modify a production database schema automatically.

### 5. Start the API

In the same terminal where you set the environment variables:

```powershell
dotnet run --project src/Marketplace.Api
```

In Development, the API uses `http://localhost:5001` so the browser can call it without a trusted local certificate. HTTPS redirection is enabled outside Development.

### 6. Start Angular

In another terminal:

```powershell
cd marketplace-web
npm ci
npm start
```

Open `http://localhost:4200`. Try `/register`, then `/account`; sign out and try `/sign-in`. The account screen is protected by an Angular guard and calls the protected API endpoint with a JWT bearer token.

## Build commands

```powershell
dotnet build Marketplace.sln
cd marketplace-web
npm ci
npm run build
```

## Test without Docker Desktop

Windows machines with SQL Server LocalDB can still test API registration, JWT login, and Angular pages. Run from the repository root in one PowerShell terminal:

```powershell
$env:ConnectionStrings__MarketplaceDb = "Server=(localdb)\MSSQLLocalDB;Database=MarketplaceDb;Trusted_Connection=True;Encrypt=False"
dotnet tool restore
dotnet ef database update --project src/Marketplace.Infrastructure --startup-project src/Marketplace.Api
dotnet run --project src/Marketplace.Api
```

In Development, leaving `RabbitMq__Password` unset selects a logging publisher so registration still works; account events are logged, not delivered. For a full RabbitMQ test, start Docker Compose and set the broker credentials as described above.

## Current learning-project limits

User accounts are persisted in SQL Server; access tokens are short-lived JWTs held in browser memory. The API assigns the `Customer` role at registration. Role administration, payments, a transactional outbox for reliable event publication, and refresh-token handling are future work. RabbitMQ carries AccountRegistered and OrderPlaced events, each on its own queue.
