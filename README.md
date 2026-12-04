# SmartExpense: Smart Expense Tracker with AI categories

Type an expense the way you'd say it, like **"Swiggy 450"** or **"Uber 220 yesterday"**. The AI reads the amount, picks the category and the date, you check it, and save. A dashboard then shows where your money goes, and a monthly budget warns you before you overspend.

**Stack:** Angular 22 (standalone components, signals) · ASP.NET Core 8 Web API · Entity Framework Core + **PostgreSQL on Neon (cloud)** · JWT auth · Google Gemini (optional, with a built-in offline "demo AI").

```
Angular app  ──HTTP + JWT──▶  ASP.NET Core API  ──▶  PostgreSQL on Neon (users, expenses)
 (localhost:4200)             (localhost:5080)   └──▶  Gemini API (key stays on the server)
                                                      └─ falls back to the demo AI if no key / on error
```

## Features

- Register / log in (BCrypt-hashed passwords, JWT tokens), edit your profile
- **Quick add with AI**: "Swiggy 450" becomes amount 450, category Food, today's date. You review it before it is saved
- Add, edit and delete expenses by hand too
- Filter by month and category, search by text, paged list
- **Dashboard**: total for the month, change vs last month, top category, donut chart by category, 6-month bar chart
- **Monthly budget** with a progress bar, a warning at 80% and an "over budget" alert
- **Download CSV** of your (filtered) expenses, safe to open in Excel
- Works with **no API key**: the demo AI uses rules and a keyword list, so the whole app still runs

There is one kind of user and no Admin on purpose. Every query is filtered by the user id inside the login token, so nobody can see anyone else's expenses.

## Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (check with `dotnet --list-sdks`, you need a line starting with `8.`)
- [Node.js 22+](https://nodejs.org) and npm
- A free [Neon](https://neon.tech) account (this is your database)
- Optional: a free [Gemini API key](https://aistudio.google.com/apikey) for real AI instead of the demo AI

## 1. Create the database on Neon

1. Sign in at https://console.neon.tech and click **New Project**. Pick any name and the region closest to you.
2. On the project dashboard click **Connect** and copy the **connection string**. It looks like this:

   ```
   postgresql://neondb_owner:npg_xxxxxxxx@ep-something-123456.ap-southeast-1.aws.neon.tech/neondb?sslmode=require
   ```

3. In `backend/ExpenseTracker.Api/`, copy `appsettings.Development.json.example` to `appsettings.Development.json` and paste the string as `ConnectionStrings:Default`:

   ```json
   {
     "ConnectionStrings": {
       "Default": "postgresql://neondb_owner:npg_xxxxxxxx@ep-something-123456.ap-southeast-1.aws.neon.tech/neondb?sslmode=require"
     },
     "Gemini": { "ApiKey": "" }
   }
   ```

   Paste the URL exactly as Neon shows it. The API converts it to the format the PostgreSQL driver needs (`ConnectionStringHelper.cs`). The Neon "key=value" form (`Host=...;Database=...;`) works too.

`appsettings.Development.json` is git-ignored, so your database password never reaches GitHub. You can also use an environment variable instead: `ConnectionStrings__Default` (PowerShell: `$env:ConnectionStrings__Default="..."`).

## 2. Run the backend (API on http://localhost:5080)

```bash
cd backend/ExpenseTracker.Api
dotnet restore
dotnet run
```

The tables (`Users`, `Expenses`) are created in your Neon database automatically on the first run. API docs (Swagger) are at http://localhost:5080/swagger.

The first request after a quiet period can take a few seconds: Neon's free database goes to sleep and wakes up on demand. The API retries automatically.

## 3. Run the frontend (app on http://localhost:4200)

In a second terminal:

```bash
cd frontend
npm install
npm start
```

Open http://localhost:4200, register an account, and add your first expense.

## Turn on the real AI (optional)

1. Open `backend/ExpenseTracker.Api/appsettings.Development.json`.
2. Put your Gemini key in `Gemini:ApiKey`.
3. Restart the API. The badge in the top bar changes from **Demo AI** to **Gemini AI**.

Environment variable alternative: `Gemini__ApiKey`. The model name is configurable (`Gemini:Model` in `appsettings.json`, default `gemini-2.5-flash`). If Google retires that model, change it to a current Gemini model name.

## Project structure

```
backend/ExpenseTracker.Api/
  Controllers/   Auth, Expenses, Dashboard, Budget, Profile, System (thin: validate, call services, return DTOs)
  Services/      TokenService (JWT), Categories, DashboardCalculator, CsvWriter, ConnectionStringHelper
  Services/Ai/   IAiService, GeminiAiService, MockAiService (demo), ResilientAiService (Gemini, falls back to demo)
  Models/ Data/  EF Core entities (User, Expense) and DbContext
  Dtos/          Request/response shapes (entities are never returned directly)
  Program.cs     DI, JWT, CORS, Swagger, database, error handling, pipeline order
backend/ExpenseTracker.Tests/   xUnit tests for the parser, dashboard maths, CSV, connection string, AI reply checks

frontend/src/app/
  core/          AuthService, HTTP interceptor, route guards, ApiService, helpers, models
  pages/         auth, expenses (list + add/edit editor), dashboard, profile (each lazy-loaded)
```

## API overview

| Method | Route | Auth | Purpose |
|---|---|---|---|
| POST | `/api/auth/register` | no | Create account, returns JWT |
| POST | `/api/auth/login` | no | Log in, returns JWT |
| GET | `/api/system/info` | no | Which AI is active (`gemini` or `demo`) and the category list |
| GET | `/api/expenses` | yes | Your expenses. Filters: `month`, `category`, `search`, `from`, `to`, `page`, `pageSize` |
| POST | `/api/expenses` | yes | Add an expense |
| GET | `/api/expenses/{id}` | yes | One expense |
| PUT | `/api/expenses/{id}` | yes | Edit an expense |
| DELETE | `/api/expenses/{id}` | yes | Delete an expense |
| POST | `/api/expenses/parse` | yes | AI quick add: text in, suggested amount/category/date out (nothing is saved) |
| GET | `/api/expenses/export` | yes | Download a CSV (same filters as the list) |
| GET | `/api/dashboard?month=2026-12` | yes | Totals, category split, 6-month trend, budget status |
| GET / PUT | `/api/budget` | yes | Read or set the monthly budget (0 or null removes it) |
| GET / PUT | `/api/profile` | yes | Your name and email; change name or password (returns a fresh token) |

## Tests

```bash
cd backend/ExpenseTracker.Tests && dotnet test     # parser, dashboard maths, CSV, connection string
cd frontend && npm test                             # date, money, chart and error helpers
```

## Push to GitHub

1. Create an **empty** repository on GitHub (no README, no .gitignore).
2. In the project root:

```bash
git init
git add .
git commit -m "Initial commit: smart expense tracker"
git branch -M main
git remote add origin https://github.com/YOUR-USERNAME/YOUR-REPO.git
git push -u origin main
```

The included `.gitignore` keeps `node_modules`, build output, your database connection string and your API key out of the repo. Before pushing, check `git status` and make sure `appsettings.Development.json` is **not** listed. A GitHub Actions workflow (`.github/workflows/ci.yml`) builds and tests both apps on every push.

## Troubleshooting

| Problem | Fix |
|---|---|
| `You must install or update .NET` | Install the .NET **8** SDK, then `dotnet --list-sdks` should show `8.x` |
| `The database connection string is empty` | Create `appsettings.Development.json` (step 1) and paste your Neon string |
| `password authentication failed` | Copy the connection string again from Neon (Connect button). Reset the password in Neon if needed |
| `Could not connect to the database` | Check your internet and that the Neon project exists and is not suspended |
| Browser shows "Cannot reach the server" | The API is not running. Start it (step 2) and check it listens on port 5080 |
| First request is slow | Neon wakes its free database on demand. Wait a few seconds and it speeds up |
| Port already in use | Change `applicationUrl` in `Properties/launchSettings.json` and `API_URL` in `frontend/src/app/core/config.ts` together |

## Changing the tables later

On start-up the API calls `EnsureCreated()`, which creates the tables when they are missing but **never changes tables that already exist**. For a demo that is fine. If you add or rename columns later, switch to EF Core migrations (`dotnet tool install --global dotnet-ef`, then `dotnet ef migrations add Initial`, and replace `EnsureCreated()` with `Migrate()` in `Program.cs`). Do this against a fresh Neon branch or after dropping the old tables, because migrations expect to create the tables themselves.

## Ideas to extend it

- EF Core migrations and API integration tests
- Rate-limit the AI endpoint per user (it calls an external, paid-per-use service)
- Recurring expenses (rent, subscriptions) and multiple currencies
- Deploy: Angular to Vercel/Netlify, API to Render/Azure App Service (your database is already in the cloud)

See [docs/INTERVIEW_NOTES.md](docs/INTERVIEW_NOTES.md) for a cheat sheet on explaining this project in an interview.
