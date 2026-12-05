# Booking API

[![CI/CD](https://github.com/Pjekpo/booking-api/actions/workflows/ci-cd.yml/badge.svg)](https://github.com/Pjekpo/booking-api/actions/workflows/ci-cd.yml)

A consultation booking API in **C# / ASP.NET Core (.NET 10)** on **SQL Server**, deployed to **Azure App Service** with **Azure SQL** by **GitHub Actions**.

**Live API docs:** [booking-api-pjekpo.azurewebsites.net/swagger](https://booking-api-pjekpo.azurewebsites.net/swagger) (free tier, so the first request after a quiet spell takes a few seconds)

It is modelled on the booking flow I built for [Coach4Improvement](https://coach4improvement.co.uk), a CQC compliance consultancy: clients sign in, pick a date, see the free one-hour slots, and book a service. This is a separate demo repository, so the client's live site is untouched.

## Contents

- [Tech stack](#tech-stack)
- [Architecture](#architecture)
- [SOLID and dependency injection](#solid-and-dependency-injection)
- [Database and T-SQL](#database-and-t-sql)
- [API endpoints](#api-endpoints)
- [Run it locally](#run-it-locally)
- [Tests](#tests)
- [CI/CD](#cicd)
- [Deploy to Azure](#deploy-to-azure)
- [Front end](#front-end)
- [Delivery: two-week sprints](#delivery-two-week-sprints)

## Tech stack

| Area | Tools |
| --- | --- |
| API | ASP.NET Core Web API (.NET 10 LTS), C#, controllers, ProblemDetails (RFC 9457), rate limiting, health checks |
| Data | Entity Framework Core 10, SQL Server 2022 (Docker locally), Azure SQL Database in the cloud |
| SQL | Hand-written T-SQL: a set-based stored procedure and two reporting views, applied by EF Core migrations |
| Security | JWT bearer authentication, role-based authorisation, PBKDF2 password hashing |
| Docs | Swagger UI (Swashbuckle) with a JWT Authorize button and XML comments |
| Tests | xUnit, Moq, `WebApplicationFactory`, Testcontainers (real SQL Server per test run) |
| DevOps | GitHub Actions, EF Core migrations bundle, OIDC sign-in to Azure, Azure App Service (Linux) |
| Process | Two-week sprints in Jira (backlog in [`docs/jira-backlog.csv`](docs/jira-backlog.csv)) |

## Architecture

```mermaid
flowchart LR
    FE["React + TypeScript<br/>Coach4Improvement booking page"] -->|HTTPS + JWT| API
    subgraph API["BookingApi.Api"]
        CTRL["Controllers<br/>auth, services, availability, bookings, admin"]
    end
    CTRL --> APP["BookingApi.Application<br/>use cases, DTOs, interfaces"]
    APP --> DOM["BookingApi.Domain<br/>entities and business rules"]
    INF["BookingApi.Infrastructure<br/>EF Core, T-SQL, JWT, clock"] -. implements interfaces .-> APP
    INF --> DB[("SQL Server / Azure SQL<br/>tables, views, stored procedure")]
```

```
src/
  BookingApi.Domain/          Entities (Booking, User, ServiceOffering, AvailabilityRule, BlockedDate) and their rules
  BookingApi.Application/     Use-case services, request/response contracts, Result type, interfaces
  BookingApi.Infrastructure/  DbContext, EF configurations, migrations, repositories, SQL scripts, JWT, password hashing
  BookingApi.Api/             Controllers, authentication, Swagger, rate limiting, Program.cs
tests/
  BookingApi.UnitTests/         xUnit + Moq: services, domain rules, JWT, password hashing, controllers
  BookingApi.IntegrationTests/  Full HTTP tests against SQL Server in Docker (Testcontainers)
```

References only point inwards: the Api knows about everything, Infrastructure knows Application and Domain, Application knows Domain, and Domain knows nothing. The Application project has no reference to EF Core, SQL Server or ASP.NET Core.

## SOLID and dependency injection

| Principle | Where it shows up |
| --- | --- |
| **Single responsibility** | `BookingService` handles booking use cases only. `UnitOfWork` only saves and translates SQL Server errors. `JwtTokenService` only issues tokens. Controllers only map HTTP to use cases and results to status codes. |
| **Open/closed** | EF Core configurations are picked up by `ApplyConfigurationsFromAssembly`, so a new table needs a new configuration class, not an edit to the `DbContext`. New errors are added to `Errors` without touching the HTTP mapping. |
| **Liskov substitution** | Any `IClock` works: `BusinessClock` (UK time) in production, a Moq mock with a fixed time in tests. The same goes for every repository and query interface. |
| **Interface segregation** | Small, focused interfaces (`ISlotAvailabilityQuery`, `IReportingQueries`, `IPasswordHasher`, `ITokenService`, one repository per aggregate) instead of one large data service. |
| **Dependency inversion** | Application defines the interfaces it needs; Infrastructure implements them. `Program.cs` is the composition root that wires them together. |

**Dependency injection details**

- `AddApplication()` and `AddInfrastructure()` register each layer's services, so `Program.cs` stays short.
- Lifetimes: the `DbContext`, repositories and use-case services are **scoped** (one per request); the clock, token service and password hasher are **singletons** because they hold no per-request state.
- Settings use the **options pattern** with validation at start-up: the app refuses to start if the JWT signing key is missing or shorter than 32 characters.
- Services return a `Result<T>` for expected failures (slot taken, not found) instead of throwing, so every failure path is visible in the signature and easy to unit test.

## Database and T-SQL

**Tables:** `Users`, `Services`, `AvailabilityRules` (weekly working hours), `BlockedDates` (days off) and `Bookings`. The initial migration seeds the ten services from the Coach4Improvement site and the same hours as the live booking page (hourly slots, 09:00 to 17:00 starts, every day).

**Hand-written T-SQL** lives in [`src/BookingApi.Infrastructure/Persistence/Sql`](src/BookingApi.Infrastructure/Persistence/Sql) and is applied by the `AddReportingViewsAndSlotProcedure` migration:

| Object | What it does | Used by |
| --- | --- | --- |
| `dbo.usp_GetAvailableSlots` | Expands the weekly rules into slots for a date range using a set-based numbers table (no loops or cursors), then removes blocked days, slots that overlap a confirmed booking, and slots already in the past. Works whatever the server's `DATEFIRST` setting is. | `GET /api/availability` and the booking check |
| `dbo.vw_UpcomingBookings` | Confirmed bookings from today (UK date) with service and client details. | `GET /api/admin/bookings/upcoming` |
| `dbo.vw_DailyBookingSummary` | Bookings per day by status, plus confirmed revenue. | `GET /api/admin/reports/daily-summary` |

The views are mapped to EF Core keyless entities; the procedure is called with `Database.SqlQuery<T>` and parameters, so there is no string concatenation and no SQL injection risk.

**Double booking is impossible, even under load.** Before inserting, the API asks the stored procedure whether the slot is free. If two requests pass that check at the same moment, the **filtered unique index** `UX_Bookings_Date_StartTime_Confirmed` (unique on date and start time where status is Confirmed) lets only one insert through, and the other gets a 409. A cancelled booking no longer counts, so its slot can be rebooked. Cancellations use a **rowversion** column for optimistic concurrency. An integration test fires six simultaneous bookings at one slot and checks exactly one wins.

SQL scripts are versioned (`.v1.sql`). To change a view or the procedure, add a `.v2.sql` file and a new migration rather than editing an applied script.

## API endpoints

Open `/swagger` for the interactive docs. Sign in with `POST /api/auth/login`, click **Authorize** and paste the `accessToken`.

| Method | Route | Who | Purpose |
| --- | --- | --- | --- |
| POST | `/api/auth/register` | Anyone | Create a client account, returns a JWT |
| POST | `/api/auth/login` | Anyone | Sign in, returns a JWT |
| GET | `/api/auth/me` | Signed in | Current user |
| GET | `/api/services` | Anyone | Bookable services |
| GET | `/api/availability?from=&to=` | Anyone | Free slots per day (up to 62 days) |
| POST | `/api/bookings` | Signed in | Book a slot (201, or 409 if taken) |
| GET | `/api/bookings/mine` | Signed in | My bookings |
| GET | `/api/bookings/{id}` | Owner or admin | One booking |
| POST | `/api/bookings/{id}/cancel` | Owner or admin | Cancel before it starts |
| GET, POST, PUT, DELETE | `/api/admin/services` | Admin | Manage services (delete deactivates) |
| GET, PUT | `/api/admin/availability/rules` | Admin | Weekly working hours |
| GET, POST, DELETE | `/api/admin/blocked-dates` | Admin | Days off |
| GET | `/api/admin/bookings/upcoming` | Admin | Upcoming bookings (view) |
| GET | `/api/admin/reports/daily-summary?from=&to=` | Admin | Daily totals (view) |
| GET | `/health` | Anyone | Health check, including the database |

Errors are returned as RFC 9457 problem details with a machine-readable `code`, for example `bookings.slot_unavailable`.

## Run it locally

**You need:** the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and Docker Desktop.

```bash
git clone https://github.com/Pjekpo/booking-api.git
cd booking-api

# 1. Start SQL Server 2022 in Docker
docker compose up -d

# 2. Run the API (applies migrations and seeds the admin on start-up)
dotnet run --project src/BookingApi.Api --launch-profile http
```

Open http://localhost:5080/swagger. The development admin account is `admin@booking.local` / `Admin_Dev_Pa55word!` (local only, set in `appsettings.Development.json`).

**Migrations**

```bash
dotnet tool restore
dotnet ef migrations add <Name> -p src/BookingApi.Infrastructure -s src/BookingApi.Infrastructure -o Persistence/Migrations
dotnet ef database update -p src/BookingApi.Infrastructure -s src/BookingApi.Infrastructure
```

## Tests

```bash
dotnet test
```

- **Unit tests (54):** xUnit with Moq. The services are tested with mocked repositories, a mocked clock fixed in time, and mocked token and password services, covering every success and failure path (slot taken, slot in the past, race lost at the unique index, cancelling someone else's booking, concurrency conflicts, invalid working hours). Domain rules, JWT signing and password hashing are tested directly.
- **Integration tests (13):** Testcontainers starts a real SQL Server 2022 container, `WebApplicationFactory` hosts the API in memory, and the tests go through HTTP, EF Core, the stored procedure, the views and the unique index. Docker must be running.

## CI/CD

[`.github/workflows/ci-cd.yml`](.github/workflows/ci-cd.yml) runs on every push and pull request:

1. **Build** in Release with warnings treated as errors.
2. **Unit tests**, then **integration tests** against SQL Server in Docker, with results uploaded as an artifact.
3. **Publish** the API and build an **EF Core migrations bundle** (a single executable that upgrades the database).
4. **Deploy** (pushes to `main` only, once Azure is set up): sign in to Azure with **OIDC** (no stored Azure passwords), open the Azure SQL firewall for the runner, run the migrations bundle, close the firewall, deploy to App Service, then smoke test `/health`.

The app itself never runs migrations in Azure, so its database login does not need schema-change rights.

## Deploy to Azure

One-time setup from Windows PowerShell. You need the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) signed in (`az login`). If the [GitHub CLI](https://cli.github.com) is signed in too (`gh auth login`), the script also fills in the GitHub secrets and starts the deploy.

```powershell
git clone https://github.com/Pjekpo/booking-api.git
cd booking-api
powershell -ExecutionPolicy Bypass -File .\scripts\setup-azure.ps1
```

[`scripts/setup-azure.ps1`](scripts/setup-azure.ps1) asks before creating anything and is safe to re-run. It sets up:

| What | Details |
| --- | --- |
| Region | UK South first, then the nearest region that accepts new resources (new subscriptions are often shut out of the busiest regions). This deployment runs in Sweden Central. |
| Resource group | `rg-booking-api` |
| Azure SQL | Server `sql-booking-api-pjekpo` (plus a region suffix in a fallback region) with the free `BookingDb` database (serverless, set to pause at the monthly free limit instead of billing), plus a firewall rule that lets Azure services connect |
| App Service | Free Linux F1 plan and the `booking-api-pjekpo` web app on .NET 10, HTTPS only |
| App settings | Connection string, a generated JWT signing key, the API admin account and the CORS origins |
| GitHub identity | App registration `github-booking-api` with a federated credential for this repo's `production` environment and Contributor on the resource group only. No client secret exists. |
| GitHub settings | Secrets `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID`, `AZURE_SQL_CONNECTION_STRING` and variables `AZURE_RESOURCE_GROUP`, `AZURE_SQL_SERVER`, `AZURE_WEBAPP_NAME`. Set with `gh`, or printed for you to add under Settings > Secrets and variables > Actions. |

Azure names are global, so if one is taken, re-run with `-Suffix <something-else>`.

The next pipeline run on `main` applies the migrations and deploys. Swagger is then at `https://<app-name>.azurewebsites.net/swagger`. On the F1 plan the app sleeps when idle and the free database pauses, so the first request after a quiet spell is slow.

## Front end

The existing Coach4Improvement React + TypeScript front end calls this API on the [`booking-api` branch](https://github.com/Pjekpo/Coach4Improvement/tree/booking-api) of its repo. Setting `VITE_BOOKING_API_URL` (for example `http://localhost:5080`) switches sign-in and the booking page from Supabase to this API: services come from `/api/services`, the calendar from `/api/availability`, and bookings go to `/api/bookings`. Without the variable the site behaves exactly as it does live.

## Delivery: two-week sprints

The work is organised as two two-week sprints in Jira, both now closed with every story done. [`docs/jira-backlog.csv`](docs/jira-backlog.csv) holds every story with its acceptance criteria and points, ready for Jira's CSV import.

### Sprint 1: book a slot safely (33 points)

**Goal:** a client can see free slots and book one against SQL Server, with no double bookings.

| Key | Story | Points |
| --- | --- | --- |
| BA-1 | Set up the solution structure and CI build | 3 |
| BA-2 | Run SQL Server in Docker and model the schema with EF Core | 5 |
| BA-3 | List the bookable services | 1 |
| BA-4 | Show free slots from a T-SQL stored procedure | 8 |
| BA-5 | Register and sign in with JWT | 5 |
| BA-6 | Book a slot without double booking | 8 |
| BA-7 | Unit test the booking rules with xUnit and Moq | 3 |

**Sprint review notes** (closed 5 December 2026)

- **Completed:** all 7 stories, 33 of 33 points.
- **Demo:** in Swagger, registered a client, listed the services, loaded free slots from `dbo.usp_GetAvailableSlots`, booked a slot, then booked the same slot again and got a 409.
- **What went well:** the stored procedure is set based and gives the same results whatever the server's `DATEFIRST` setting. The filtered unique index stops double bookings at the database, not just in code.
- **What to improve:** every seeded service uses the £150 consultation fee from the live booking form. Real per-service prices are needed from the client.
- **Carried over:** nothing.

### Sprint 2: coach tools, reporting and Azure (35 points)

**Goal:** the coach can manage availability and see reports, and the API runs on Azure with the website calling it.

| Key | Story | Points |
| --- | --- | --- |
| BA-8 | Cancel a booking | 3 |
| BA-9 | Manage working hours and blocked days | 5 |
| BA-10 | Reporting views for the coach | 5 |
| BA-11 | Integration tests against a real SQL Server | 5 |
| BA-12 | Document the API in Swagger with JWT | 2 |
| BA-13 | Deploy to Azure App Service and Azure SQL from GitHub Actions | 8 |
| BA-14 | Point the Coach4Improvement front end at the API | 5 |
| BA-15 | Write the README and sprint review notes | 2 |

**Sprint review notes** (closed 5 December 2026)

- **Completed:** all 8 stories, 35 of 35 points.
- **Demo:** the live Swagger on Azure, the admin endpoints (working hours, blocked days, reports from the two views), and the Coach4Improvement booking page booking through the API on its `booking-api` branch.
- **What went well:** GitHub Actions signs in to Azure with OIDC, so no Azure password is stored anywhere. Database changes ship as an EF Core migrations bundle that runs before the app deploys. The 13 integration tests run against a real SQL Server in CI, including a race test where six simultaneous bookings for one slot leave exactly one.
- **What to improve:** first-time Azure setup hit four problems, now handled in `scripts/setup-azure.ps1`. Azure refused new SQL servers for this subscription in UK South, UK West, North Europe and West Europe, so the script now tries regions in order (this deployment is in Sweden Central). GitHub's OIDC token used a subject with the account and repo IDs, so both subject formats are registered. Newer Azure CLI versions return runtimes as objects. The deploy job first skipped manual runs.
- **Carried over:** nothing. Known follow-ups: the front-end branch is not merged, so the live site still books through Supabase, and booking emails are not sent when the site uses the API.
