# 2. .NET architecture and dependency injection

## Project layers

| Project | Contains | Why it exists |
|---|---|---|
| `Marketplace.Domain` | Product, order, and user entities; business invariants | Rules work without web or persistence frameworks |
| `Marketplace.Contracts` | Event payloads shared across application and transport code | Message schema has a clear, versionable home |
| `Marketplace.Application` | Use cases and interfaces such as `IProductRepository` and `IMessagePublisher` | States what the system needs without choosing a vendor implementation |
| `Marketplace.Infrastructure` | EF Core context/repositories, password hasher, JWT issuer, RabbitMQ publisher/consumer | Implements technical details behind application interfaces |
| `Marketplace.Api` | Controllers, HTTP/auth configuration, DI composition root | Translates HTTP into use cases and assembles the application |
| `marketplace-web` | Angular routes, page components, forms, services | Browser-facing experience, independent from server internals |

Dependencies point inward: API and Infrastructure may depend on Application and Domain; Domain does not depend on outer projects.

## Request flow: product list

1. Angular `HomeComponent` calls `ProductService.getProducts()`.
2. `GET /api/products` enters `ProductsController`.
3. `ListProductsHandler` asks `IProductRepository` for active products.
4. DI supplies `SqlProductRepository`.
5. EF Core translates the LINQ query into SQL Server SQL; the controller returns JSON.

The controller does not construct a SQL repository. The use case does not know SQL Server exists.

## Dependency injection: what, why, when, where

DI gives a class its collaborators instead of having the class create concrete dependencies. This reduces coupling, centralizes lifetime/configuration, and makes implementations replaceable. Registration is in `src/Marketplace.Api/Program.cs`, the composition root.

- `AddDbContext<MarketplaceDbContext>` is scoped because a DbContext tracks one request/unit of work and is not thread-safe.
- SQL repositories are scoped because they use the scoped DbContext.
- Password hasher and token issuer are singleton stateless services.
- `RabbitMqMessagePublisher` is singleton to reuse a long-lived broker connection; it opens a channel per publish.
- `AuthenticationService` and query handlers are scoped so a request shares its repository/DbContext scope.
- `AccountRegisteredConsumer` is a process-lifetime hosted worker.

**Lifetime rule:** a singleton must not capture a scoped service. If a background worker needs SQL access, create an `IServiceScopeFactory` scope per unit of work.

## SOLID in the wiring

Application owns interfaces; Infrastructure implements them; Program.cs selects implementations. This is Dependency Inversion in practice. Add a new adapter by implementing the interface, registering it, and documenting it. Avoid injecting `IServiceProvider` into business classes as a service locator.

## Error handling and cancellation

Controllers bind/validate requests and translate outcomes into HTTP status codes. Application methods accept `CancellationToken` and pass it to database/message operations. Keep exception details out of client responses; use structured server logs for diagnostics.
