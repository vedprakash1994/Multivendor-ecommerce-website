# 8. Local workflow and verification

## Start infrastructure

1. Copy `.env.example` to `.env`; replace both sample values.
2. Start Docker Desktop with Linux containers.
3. Run `docker compose up -d` from the repository root.
4. Check `docker compose ps`; inspect `docker compose logs -f sqlserver rabbitmq` if a service is not ready.

SQL Server uses port 1433 and a named volume. RabbitMQ uses port 5672; the management UI is at port 15672 with credentials from `.env`.

## Configure and start the API

In the API PowerShell terminal, set `MSSQL_SA_PASSWORD`, `ConnectionStrings__MarketplaceDb`, `RabbitMq__UserName`, and `RabbitMq__Password` as shown in the root README. Then run:

```powershell
dotnet tool restore
dotnet ef database update --project src/Marketplace.Infrastructure --startup-project src/Marketplace.Api
dotnet run --project src/Marketplace.Api
```

The design-time factory reads `ConnectionStrings__MarketplaceDb`; runtime uses the same environment setting. Development creates a temporary JWT key automatically.

## Start Angular

```powershell
cd marketplace-web
npm ci
npm start
```

Open `http://localhost:4200`, try product search, register, visit the account page, sign out, and sign back in. RabbitMQ management at `http://localhost:15672` shows the durable queue; API logs show consumed events.

## Test without Docker Desktop

Windows machines with SQL Server LocalDB can still test API registration, JWT login, and Angular pages. Set `ConnectionStrings__MarketplaceDb` to `Server=(localdb)\MSSQLLocalDB;Database=MarketplaceDb;Trusted_Connection=True;Encrypt=False`, apply migrations, and run the API. In Development, if `RabbitMq__Password` is unset, `LoggingMessagePublisher` logs the event type instead of connecting to a broker. This mode does not test RabbitMQ delivery; use Compose for that.

## Verification commands

```powershell
dotnet build Marketplace.sln
dotnet test Marketplace.sln
cd marketplace-web
npm ci
npm run build
```

No automated test projects exist yet, so `dotnet test` has no application tests to run. Add domain unit tests and integration tests using disposable SQL Server/RabbitMQ containers.

## Troubleshooting

- **Docker daemon error:** start Docker Desktop and wait for the engine.
- **SQL login error:** match the API connection password to the SQL SA password in `.env`; a changed initial password may require recreating the local SQL volume.
- **SQL refused:** wait for SQL Server initialization, then rerun `dotnet ef database update`.
- **RabbitMQ auth refused:** match `RabbitMq__UserName`/`RabbitMq__Password` with `.env`; the API runs outside Docker and connects through localhost.
- **CORS/HTTPS issue:** browse from `http://localhost:4200` and use the API Development URL `http://localhost:5001`. Production requires HTTPS.
- **EF command missing:** run `dotnet tool restore` from the repository root.
- **Angular package issue:** run `npm ci` from `marketplace-web`.
