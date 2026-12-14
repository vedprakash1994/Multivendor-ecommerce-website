# Automated tests (xUnit)

```powershell
dotnet test --solution Marketplace.sln
```

`global.json` opts into **Microsoft.Testing.Platform** (`"test": { "runner": "Microsoft.Testing.Platform" }`). The .NET 10+ SDK requires this for xunit.v3; without it `dotnet test` stops with a VSTest error.

## Two kinds of test

| Project | What it tests | Needs | Speed |
|---|---|---|---|
| `tests/Marketplace.UnitTests` | Domain rules (`Product`, `Seller`, `MarketplaceUser`) and application services with fakes | nothing | ~2 s |
| `tests/Marketplace.Api.IntegrationTests` | The real API over HTTP: JWT, roles, onboarding, ownership, catalog, migrations | SQL Server | ~15 s |

**Unit tests** check one class in isolation. Example: `Seller` cannot be approved twice. Repositories are replaced by small hand-written **fakes** (`tests/Marketplace.UnitTests/Fakes/Fakes.cs`), in-memory lists that behave like the real thing. Moq or NSubstitute would also work; fakes are often clearer for repositories and need no extra library.

**Integration tests** start the whole API in memory with `WebApplicationFactory<Program>` and call it with a real `HttpClient`. They use a separate database, **`MarketplaceDb_Tests`**, which is deleted and rebuilt with the real migrations at the start of every run, so your development data is never touched and the migrations themselves are tested. The only fake is the message broker: `RecordingMessagePublisher` lets a test check that registration published `AccountRegistered`.

The test database connection comes from the `MARKETPLACE_TEST_DB` environment variable (set by `dev-setup.ps1`); without it the tests try SQL Server LocalDB.

## Patterns used

- **Arrange / Act / Assert** in every test, separated by blank lines.
- **Test names are sentences**: `A_seller_cannot_change_another_sellers_product`. A failing test name tells you what broke.
- **`[Theory]` + `[InlineData]`** run one test with many inputs.
- **Decimals in theories:** attributes cannot hold `decimal`, so `[InlineData(0.01)]` passes the `double` 0.01000000000000000020816…, which the domain rightly rejects as "more than 2 decimals". Use `TheoryData<decimal>` + `[MemberData]`, or pass strings and parse. (This bug happened while writing these tests.)
- **Collection fixture** (`[Collection("API")]`): all integration test classes share one running app and database, created once.
- **Unique data per test** (`UniqueEmail()`, `Unique("Shop")`) instead of cleanup, so tests never depend on each other.

## What the integration tests prove

- Registration returns a Customer token and publishes an event; duplicate email gives 409; invalid input gives 400.
- Wrong password and unknown email give the **same** 401 response (no account discovery); a tampered JWT gives 401.
- Every protected endpoint gives 401 without a token and 403 with the wrong role; an admin is not a seller.
- Seller onboarding end to end, including reject → resubmit and case-insensitive unique shop names.
- **Ownership (IDOR):** a second seller gets 404 for read, edit and hide on the first seller's product, and the product is unchanged.
- Catalog: demo data from migrations, search by product and shop, hidden products excluded, filters + sorting + paging together, invalid queries give 400, and `' OR 1=1 --`, `%` and `_` are searched literally.

## When to write which

Write a **unit test** for every business rule you add to a domain class or service: it is fast and pinpoints the bug. Write an **integration test** for every new endpoint, especially its 401/403/404 behaviour: that is where security bugs hide. `dev-setup.cmd` runs all tests on every setup.
