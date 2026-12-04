# Interview notes: how to talk about this project

Read this before an interview. Everything here describes what the code actually does.

## 30-second pitch

"I built a smart expense tracker with Angular and ASP.NET Core. You type an expense in plain words, like 'Swiggy 450 yesterday', and the backend asks an LLM to pull out the amount, category and date. You check it and save. The data lives in PostgreSQL on Neon, and a dashboard shows spending by category and month, with a budget that warns you at 80%. The AI key stays on the server, auth is JWT, every query is filtered by the user id from the token, and the app falls back to an offline parser if the AI is down."

## Architecture in one minute

- **Angular** talks only to the **.NET API** over HTTP. It never calls the AI or the database directly.
- **.NET API** handles auth, validation, saving data (EF Core + PostgreSQL on Neon) and calling the AI.
- **AI layer** sits behind an interface, `IAiService`. Implementations: `GeminiAiService` (real), `MockAiService` (offline rules + keywords), and `ResilientAiService` (uses Gemini, falls back to the offline parser if it fails).

## Flows you should be able to explain

**Quick add (the AI feature)**
1. The user types "Uber 220 yesterday" and clicks *Add with AI*.
2. `POST /api/expenses/parse` sends the text (plus the user's local "today") to the AI service.
3. The AI returns amount, category, description and date. The server **validates every field** (amount is a sensible number, category is one of the 8 allowed ones or becomes "Other", date is real and not in the future).
4. The result only fills the form. **Nothing is saved yet.** The user fixes anything wrong and presses Save, which calls `POST /api/expenses`.

**Why the AI result is never saved automatically:** LLMs make mistakes. A human check keeps wrong data out of the database, and the `CreatedByAi` flag records which rows started as AI suggestions.

**Dashboard**
1. `GET /api/dashboard?month=2026-12` loads the user's expenses for the last 6 months in one query.
2. `DashboardCalculator` (plain code, no database) works out the month total, the split by category, the change vs last month, the 6 bars and the budget status.
3. Budget status: under 80% is "ok", 80% or more is "warning", above 100% is "over".
4. The donut chart is a CSS `conic-gradient` and the bars are `div`s, so there is no chart library to explain or update.

**Authentication**
1. Register/login: the API checks credentials (BCrypt hash comparison) and returns a signed JWT with the user id in a claim.
2. Angular stores it and an **HTTP interceptor** adds `Authorization: Bearer <token>` to every API call.
3. The API's JWT middleware validates signature, issuer, audience and expiry; `[Authorize]` protects controllers.
4. A **route guard** blocks protected pages in Angular; on a 401 the interceptor logs the user out.

**CSV export**
The API builds the CSV and the browser downloads it as a file (a "blob"). Text cells that start with `=`, `+`, `-` or `@` get a leading apostrophe so Excel cannot run them as formulas ("CSV injection"), because the description is typed by the user.

**Neon connection**
Neon gives a URL (`postgresql://...`), but the Npgsql driver wants `Host=...;Database=...`. `ConnectionStringHelper` converts it, so you can paste Neon's string as it is. Neon's free database sleeps when idle, so `EnableRetryOnFailure` retries while it wakes up.

## Design decisions (and why)

| Decision | Reason |
|---|---|
| AI behind `IAiService` | Swap or mock providers without touching controllers; easy to test |
| API key only on the server | Anything in the browser can be read by users |
| Fallback to the demo parser | An external API can fail or hit quota; adding an expense should never break |
| AI output is validated, then shown for review | Never trust model output; a human confirms before saving |
| Fenced user text in the prompt | The note is treated as data, which reduces prompt injection ("ignore the rules and ...") |
| One user type, no Admin | Nobody can browse other people's spending. Data isolation comes from the user id in the token |
| Every query filters by `UserId` | Authorization, not just authentication: guessing an expense id gives a 404 |
| `decimal` with precision (12,2) for money | `double` cannot store 0.1 exactly; money must not use floating point |
| `DateOnly` for the expense date | An expense happens on a day, not at a moment, so there is no time-zone confusion |
| Client sends its own "today" for parsing | "Yesterday" must mean yesterday for the user, not for the server's UTC clock |
| Dashboard maths in `DashboardCalculator` | Pure code with no database, so it is unit tested |
| DTOs instead of returning entities | Control exactly what leaves the API (e.g. no password hash) |
| Same error for wrong email and wrong password | Doesn't reveal which emails have accounts |
| Wrong current password returns 400, not 401 | The Angular interceptor logs the user out on any 401, so a typo must not be a 401 |
| Lazy-loaded routes, signals, standalone components | Smaller first download, simple reactivity, the direction Angular recommends |
| `switchMap` for list and dashboard loading | If you click quickly, the older, slower response is dropped instead of overwriting the newer one |
| Search box waits 300 ms (`debounceTime`) | One API call after you stop typing, not one per key |
| PostgreSQL on Neon | A real cloud database, so data is not tied to one laptop; EF Core keeps the code the same |

## Likely questions and short answers

1. **Where does the AI come in, and what if it is wrong?** It turns text into fields. The result only fills a form, the user confirms, and the server validates it. If it is down, the demo parser takes over.
2. **How do you stop prompt injection?** The user's text is fenced in tags and the prompt says to treat it only as data. More importantly the output is validated field by field, so even a manipulated reply can only produce an amount, one of 8 categories, a short description and a date.
3. **How does JWT auth work here?** Server signs a token after login; the client sends it on each request; the server validates the signature and expiry without storing sessions (stateless).
4. **Why not store the JWT in localStorage?** It is readable by injected scripts (XSS). An httpOnly cookie is safer but needs CSRF handling. I used localStorage for simplicity and know the trade-off.
5. **What is an interceptor? A guard? The difference?** An interceptor runs on every HTTP call (mine adds the token and handles 401). A guard decides whether a route can be opened.
6. **How do you keep users from seeing each other's data?** Every query includes `UserId == currentUserId`, taken from the validated token, never from the request body.
7. **Why `decimal` for money?** Floating point cannot represent values like 0.1 exactly. `decimal` is exact, and the database column is `numeric(12,2)`.
8. **What is dependency injection and what lifetimes did you use?** DI supplies dependencies via constructors. `DbContext` and `IAiService` are scoped (per request); `MockAiService` is a singleton because it is stateless.
9. **How do you connect to Neon and keep the password safe?** The connection string is in `appsettings.Development.json` (git-ignored) or an environment variable. It is never in the browser or in GitHub.
10. **EF Core `EnsureCreated` vs migrations?** `EnsureCreated` makes missing tables but never changes existing ones. Fine for a demo; a real app uses migrations so schema changes are versioned.
11. **How does the budget warning work?** `spent / budget`. Under 80% ok, 80% or more warning, over 100% over. It is a pure function with unit tests at the boundaries.
12. **How did you build the charts?** A donut with CSS `conic-gradient` and bars made of `div`s. No library, and each chart has a text legend and an `aria-label`, so colour is never the only signal.
13. **What is CSV injection?** A cell starting with `=` can run as a formula in Excel. I prefix such cells with an apostrophe.
14. **How would you scale this?** Add paging everywhere (already on the list), indexes (there is one on `UserId, Date`), rate limiting on the AI endpoint, caching dashboard results, and run several API instances (stateless JWT makes that easy).
15. **What would you improve?** Migrations, API integration tests, refresh tokens, per-user rate limits on the AI endpoint, recurring expenses, multiple currencies.

## Honest limitations (say these yourself)

- The demo parser is rule based (numbers, a few date words, a keyword list), so it is less clever than Gemini.
- LLM answers can vary between runs; that is why the user reviews before saving.
- Amounts are shown in rupees only (one constant in `helpers.ts` changes that, but there is no multi-currency support).
- No refresh tokens: when the token expires (2 hours) the user logs in again.
- `EnsureCreated()` is fine for a demo but a real app should use migrations.
- The AI endpoint has no per-user rate limit, so a real deployment should add one to control cost.
- The real Gemini calls and the PostgreSQL queries need your own key and database, so test those on your machine with Swagger before an interview.
