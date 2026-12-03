# 6. Angular pages, components, and RxJS

## Page organization

Each page has three files so structure, behavior, and styling have clear homes:

- Marketplace: `home/home.component.ts`, `.html`, `.scss`.
- Sign in: `auth/sign-in/sign-in.component.ts`, `.html`, `.scss`.
- Register: `auth/register/register.component.ts`, `.html`, `.scss`.
- Account: `account/account.component.ts`, `.html`, `.scss`.
- Root shell: `app.component.ts`, `.html`, `.scss`; shared reset/tokens are in `src/styles.scss`.

`app.routes.ts` lazy-loads pages. Root only contains the router outlet, not an inline page template.

## Component and template responsibilities

- A component owns page state, form submission, and navigation decisions.
- HTML defines semantic markup and visible states; it should not make HTTP calls or contain business rules.
- Component SCSS styles its page. Shared colors/fonts/reset belong in global `styles.scss`.
- Reactive forms define constraints in TypeScript and render field-level messages in the template.
- Services own HTTP communication and cross-page auth state.

## RxJS: what, why, when, where

RxJS Observables model values arriving over time: HTTP responses, form changes, and event streams. Operators compose these streams without nested callbacks.

Catalog search in `HomeComponent` combines the product HTTP Observable with search input `valueChanges`. `debounceTime(250)` waits briefly after typing, `distinctUntilChanged()` avoids repeat work, and `map()` filters by product name. `toSignal()` exposes the latest result to Angular's template.

Authentication methods return Observables. `tap()` updates in-memory auth state after success; `finalize()` resets loading state on either success or error; `catchError()` gives the catalog an empty state if the API is unavailable. `HttpInterceptorFn` attaches bearer headers centrally.

## Token storage

This starter avoids localStorage because any script running in the page can read it. In-memory state is lost on full reload, an explicit learning-project trade-off. A production app should choose a BFF/HttpOnly cookie or a documented access/refresh-token design after threat modeling.

## Accessibility and behavior

- Inputs have labels, autocomplete hints, validation text, and `aria-invalid` state.
- Form errors use `role="alert"`; submit buttons expose loading/disabled state.
- Password reveal is a button; confirmation is validated before registration.
- Focus states and responsive layouts are in the page SCSS.
- Client validation improves usability; the API repeats validation and owns security decisions.
