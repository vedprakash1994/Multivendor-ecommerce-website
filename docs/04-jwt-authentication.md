# 5. JWT authentication and authorization

## Vocabulary

- **Authentication:** prove which user is making a request.
- **Authorization:** decide whether that authenticated user may perform an action.
- **JWT access token:** a signed, time-limited JSON token carrying identity/role claims. A signature protects integrity; it does not encrypt token contents.
- **Bearer token:** sent as `Authorization: Bearer <token>`; possession is enough to use it, so treat it as a credential.

## Current flow

1. Angular registration/sign-in form sends email and password to `/api/auth/register` or `/api/auth/login`. Production must use HTTPS; Development uses localhost HTTP for the browser test loop.
2. `AuthenticationService` calls the password hasher and `IUserRepository`.
3. `AspNetPasswordHasher` generates/verifies a salted password hash; plaintext passwords are not persisted or logged.
4. `JwtAccessTokenIssuer` creates a short-lived HMAC-SHA256 token with `sub`, `email`, and `role` claims.
5. ASP.NET Core JwtBearer middleware verifies signature, issuer, audience, and expiry on protected endpoints.
6. Angular `AuthService` keeps the access token in memory; the interceptor adds it to API calls. `authGuard` controls navigation, while the API remains the security boundary.

## What, why, when, where

- Authenticate endpoints that need a known identity, such as profile or seller management.
- Authorize by role/policy and verify resource ownership for restricted actions. A UI guard alone cannot protect API data.
- Middleware and configuration: `src/Marketplace.Api/Program.cs`.
- Token creation: `src/Marketplace.Infrastructure/Authentication/JwtAccessTokenIssuer.cs`.
- Credential flow: `AuthenticationService`; password hashing and persistence use separate interfaces.
- HTTP routes: `AuthenticationController`.
- Angular integration: `marketplace-web/src/app/auth`.

## Claims and validation

Issuer and audience identify the token authority and intended API. Validation fails if signing key, issuer, or audience differs. Tokens have a 30-minute expiry and small clock skew. Development generates a random key per process; in Production, configure a stable `Jwt:SigningKey` from a secret manager or environment variable, at least 32 bytes long.

## Security choices and limits

- Password length is at least 12 characters. Production should add rate limits, breach-password checks, email verification, and abuse monitoring.
- Public registration always creates a Customer; never let a public request choose Seller/Admin role.
- No refresh-token flow exists yet.
- Angular holds the token in memory. Full reload signs the user out. Production should evaluate a BFF with HttpOnly Secure SameSite cookies or a carefully designed short-lived access/refresh-token flow.
- JWT is stateless; early revocation needs short lifetimes, a token-version/denylist design, or centralized identity.
- Add `[Authorize]` to protected API actions and verify seller ownership on every mutation.
- Always use HTTPS; never send credentials over plain HTTP.
