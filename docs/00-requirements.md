# 1. Requirements and scope

## Product goal

Build a multi-vendor marketplace. Independent sellers list products. Customers discover products, create accounts, authenticate, and later place one checkout containing products from more than one seller. Each seller must only manage their own products and fulfill their own part of an order.

## People and permissions

| Role | Responsibilities | Current status |
|---|---|---|
| Visitor | Browse active products; register or sign in | Browse and auth screens exist |
| Customer | Manage account; eventually cart, checkout, and orders | JWT account flow exists; checkout is future work |
| Seller | Manage shop, products, inventory, and seller order lines | `SellerId` exists; seller portal is future work |
| Administrator | Approve sellers, moderate listings, manage platform settings | Future work |

## Functional requirements

1. Show active products from multiple sellers.
2. Search the catalog by product name.
3. Register an account with a validated email and a password of at least 12 characters.
4. Sign in and receive a short-lived signed JWT.
5. Reject protected API requests without a valid token.
6. Persist account and product data in SQL Server.
7. Publish an account-registration event to RabbitMQ and consume it asynchronously.
8. Keep business rules independent from database, HTTP, and broker details.

## Current business rules

- A product needs a seller, non-empty name, positive price, and non-negative stock.
- Product price and stock change through methods that enforce rules.
- An order can contain seller-specific order groups, making future fulfillment boundaries explicit.
- Registration always creates a Customer. Public registration cannot choose a privileged role.
- Duplicate email addresses are rejected by a SQL unique index.

## Quality requirements and why they matter

- **Security:** hash passwords, protect secrets, validate JWT signature/issuer/audience/lifetime, and enforce authorization on the API.
- **Data integrity:** use constraints and migrations; use transactions when checkout spans multiple rows.
- **Reliability:** assume messages may be delivered more than once. Consumers need idempotency; reliable order-to-message delivery needs a transactional outbox.
- **Maintainability:** isolate domain rules from SQL, HTTP, and broker details; keep page components focused.
- **Usability:** provide form validation, clear feedback, accessible labels, and responsive layouts.
- **Observability:** log event identifiers and outcomes, never passwords, JWTs, or signing secrets.

## Acceptance checks for this slice

- The solution and Angular production build complete.
- A visitor can browse demo products and filter by name.
- A visitor can register, sign in, and reach the protected account page.
- `GET /api/auth/me` returns 401 without a token and identity claims with a valid token.
- Registration publishes `AccountRegistered`; the consumer acknowledges and logs it.
- SQL Server retains user and product rows across API restarts because Docker uses named volumes.

## Not implemented yet

Cart, checkout, payments, seller onboarding, seller-specific product CRUD, shipping, returns, reviews, admin UI, refresh tokens, and the transactional outbox are future slices. Define their requirements, API contract, authorization rules, data model, and UI before coding them.
