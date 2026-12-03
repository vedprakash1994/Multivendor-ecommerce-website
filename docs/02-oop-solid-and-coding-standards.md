# 3. OOP, SOLID, and coding standards

## OOP concepts

| Concept | Meaning | Example |
|---|---|---|
| Encapsulation | Keep state changes behind methods that enforce valid rules | `Product.ChangePrice` rejects non-positive prices; setters are private |
| Abstraction | Describe a capability without exposing implementation details | `IUserRepository`, `IProductRepository`, `IMessagePublisher` |
| Inheritance | Derive specialized behavior from a base type | Used sparingly; composition is preferred for marketplace roles |
| Polymorphism | Different implementations fulfill one contract | The product repository can use SQL or a fake implementation without changing its handler |

An interface is not automatically better than a concrete type. Use abstractions at boundaries where dependencies or implementations may change; keep simple domain types concrete.

## SOLID applied

- **Single Responsibility:** `ProductsController` handles HTTP; `ListProductsHandler` coordinates the query; `SqlProductRepository` performs persistence.
- **Open/Closed:** add another `IMessagePublisher` implementation without rewriting `AuthenticationService`.
- **Liskov Substitution:** every repository honors the same contract: active products only, cancellation propagation, and seller ownership filtering where required.
- **Interface Segregation:** keep capabilities focused (`IUserRepository`, `IPasswordHasher`, `IAccessTokenIssuer`) instead of one large infrastructure interface.
- **Dependency Inversion:** Application defines ports; Infrastructure supplies adapters; API connects them through DI.

## Coding standards for .NET

- PascalCase for public types/members; camelCase for parameters and locals.
- One primary type per file; folder names follow feature/domain areas.
- Prefer `sealed` unless inheritance is a deliberate extension point.
- Keep domain setters private; expose intention-revealing behavior methods.
- Use `decimal` and database precision `18,2` for money, not floating point.
- Keep IDs consistent (`Guid` here); use UTC `DateTimeOffset` for timestamps.
- Use async I/O and pass `CancellationToken` through layers.
- Return DTOs from controllers, not tracked EF entities.
- Validate at the API boundary for friendly errors and in the domain for correctness.
- Do not log passwords, token contents, connection strings, or secrets.
- Keep controllers thin and organize use cases by feature.

## Coding standards for Angular

- Use standalone components and lazy route loading for pages.
- Give each page its own `.component.ts`, `.component.html`, and `.component.scss`.
- Keep HTTP calls in injectable services and presentation in templates/SCSS.
- Use typed reactive forms for user input and field-level validation.
- Keep access tokens in memory for this starter; do not place them in localStorage.
- Use semantic labels, visible focus states, responsive layouts, and accessible error feedback.
- Use RxJS operators for async composition and to debounce search input.

## When to use inheritance

Use inheritance when a subtype can replace its base type and share a stable contract. Customer, seller, and admin should be one account with roles/permissions, not a fragile `User → Seller → Admin` hierarchy. Seller ownership is a relationship, not a reason to subclass Product.
