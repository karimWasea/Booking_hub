# BookingHub

[![CI](https://github.com/karimWasea/Booking_hub/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/karimWasea/Booking_hub/actions/workflows/ci.yml)

A hotel booking backend built progressively from a simple CRUD API (**V1**) through Clean Architecture, DDD, CQRS, and Modular Monolith to Microservices on Kubernetes (**V10**).

- [docs/ROADMAP.md](docs/ROADMAP.md) – the full 10-version, 100-task learning roadmap
- [docs/learning-notes.md](docs/learning-notes.md) – version-by-version notes
- [docs/ddd/glossary.md](docs/ddd/glossary.md) – ubiquitous language glossary (36 terms)
- [docs/ddd/event-storming.md](docs/ddd/event-storming.md) – event storming board & bounded context map
- [docs/repository-and-unit-of-work.md](docs/repository-and-unit-of-work.md) – why (and when) to put repositories on top of EF Core
- [docs/ci.md](docs/ci.md) – CI workflow and branch-protection setup

## V3 – Tactical Domain-Driven Design (Tasks T21–T30)

V3 evolves BookingHub from an anemic CRUD model into a **rich domain model** that protects its own invariants, adds per-date inventory with PostgreSQL optimistic concurrency, and packages both the .NET 10 API and Angular 22 SPA for one-click Railway deployment:

- **Ubiquitous Language & Event Storming (T21):** `docs/ddd/glossary.md` and `docs/ddd/event-storming.md` with bounded contexts (`Catalog`, `Booking`, `Search`, `Identity`, `Notifications`).
- **Value Objects & Strongly Typed IDs (T22–T23):** immutable `Money`, `DateRange`, `Address`, `Email` plus `readonly record struct` IDs (`HotelId`, `RoomTypeId`, `BookingId`, `RoomInventoryId`).
- **Rich Aggregates & State Machine (T24–T25):** encapsulated `Hotel` (`Create`, `Rename`, `UpdateDetails`, `AddRoomType`, `ChangeRoomTypePrice`) and `Booking` (`Pending → Confirmed → Cancelled | Completed`, computing total price inside the aggregate).
- **Domain Policies (T26):** `WeekendPricingPolicy` (+20% on Friday/Saturday nights) and `StandardCancellationPolicy` (free until 48h before check-in, 1-night fee inside 48h, closed after cutoff).
- **Domain Events & Result Pattern (T27–T28):** events dispatched after `SaveChanges`/`Commit` (`BookingCreated`, `BookingConfirmed`, `BookingCancelled`, `BookingCompleted`, `HotelCreated`), and unified `BookingHub.Domain.Primitives.Result<T>` / `Error` mapped directly to RFC 7807 `ProblemDetails` with `errorCode`.
- **EF Core DDD Mapping & `RoomInventory` Optimistic Concurrency (T29–T30):** Fluent API configurations with `OwnsOne`, typed ID value converters, backing fields, and `room_inventories` using PostgreSQL `xmin` (`IsRowVersion()`) so 20 parallel bookings for the last room yield exactly 1 success (`201`) and 19 conflicts (`409`).

## V2 – Clean Architecture + Docker + Tests + CI (Tasks T11–T20)

V2 keeps every V1 feature but restructures the codebase around the dependency rule, adds unit and
integration tests, and ships the API as a container image with a CI pipeline.

```text
BookingHub.Api ──────► BookingHub.Application ──────► BookingHub.Domain
       │                        ▲
       └──► BookingHub.Infrastructure ──┘
```

| Project | Responsibility | References |
|---|---|---|
| `BookingHub.Domain` | Entities, value objects and pure business rules (`BookingPolicy`, `RoomAvailability`). **Zero NuGet dependencies.** | – |
| `BookingHub.Application` | Use cases (`HotelService`, `BookingService`), DTOs, validators, `Result`/`ServiceError`, persistence interfaces (`IHotelRepository`, `IBookingRepository`, `IUnitOfWork`) | Domain |
| `BookingHub.Infrastructure` | EF Core `AppDbContext`, migrations, repositories, unit of work, seed data | Application |
| `BookingHub.Api` | Thin controllers, middleware, Serilog, health checks, composition root | Application, Infrastructure |

Controllers only translate HTTP to service calls and service results to status codes /
`ProblemDetails`. Expected failures (validation, not found, conflict) travel as `Result<T>` +
`ServiceError`; unexpected failures go through the global exception handler.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Docker](https://www.docker.com/products/docker-desktop/) (Docker Desktop with Linux containers)
- [Node.js](https://nodejs.org/) (v22+ / v24+ with npm, for the Angular frontend)
- Optional: `dotnet-ef` CLI (`dotnet tool install --global dotnet-ef`)

## Quick Start with Docker Compose

The whole stack – API, PostgreSQL and pgAdmin – starts with one command:

```bash
docker compose up --build
```

| Service | URL | Notes |
|---|---|---|
| API | `http://localhost:8081` | Scalar UI at `/scalar/v1`, OpenAPI at `/openapi/v1.json` |
| PostgreSQL | `localhost:5433` | database `bookinghub`, user `postgres` |
| pgAdmin | `http://localhost:5050` | `admin@bookinghub.com` / `admin` by default |

Copy `.env.example` to `.env` to override ports and credentials. PostgreSQL has a
`pg_isready` healthcheck and the API waits for it (`depends_on: condition: service_healthy`).
Migrations and seed data run on startup **in Development only**; the compose stack sets
`ASPNETCORE_ENVIRONMENT=Development`.

Stop the stack with:

```bash
docker compose down
```

Add `-v` to also remove the database and pgAdmin volumes.

## Run Locally (without Docker Compose)

### 1. Start PostgreSQL

```bash
docker run -d \
  --name bookinghub-postgres \
  -e POSTGRES_USER=postgres \
  -e POSTGRES_PASSWORD=postgres \
  -e POSTGRES_DB=bookinghub \
  -p 5432:5432 \
  -v bookinghub_pgdata:/var/lib/postgresql/data \
  --restart unless-stopped \
  postgres:17
```

### 2. Configure the Connection String

Secrets never live in committed files. Use .NET User Secrets:

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" \
  "Host=localhost;Port=5432;Database=bookinghub;Username=postgres;Password=postgres" \
  --project src/BookingHub.Api
```

Alternatively pass `ConnectionStrings__DefaultConnection` as an environment variable.

### 3. Run the API

```bash
dotnet run --project src/BookingHub.Api
```

In `Development`, startup applies pending migrations and seeds **10 hotels across 3 cities**
(`Cairo`, `Alexandria`, `Sharm El Sheikh`) when the `hotels` table is empty.

### 4. Try the Endpoints

- **Scalar OpenAPI UI:** `http://localhost:5241/scalar/v1`
- **OpenAPI JSON:** `http://localhost:5241/openapi/v1.json`
- **Health:** `http://localhost:5241/health/live` and `http://localhost:5241/health/ready`
- **HTTP requests file:** [BookingHub.http](BookingHub.http)

## Run the Angular Frontend

In a second terminal (with the API running on `http://localhost:5241`):

```bash
cd src/BookingHub.Web
npm install
npm start
```

If you started the API with `docker compose up` (port `8081`), use:

```bash
npm run start:docker
```

Open **`http://localhost:4200`** (`proxy.conf.json` forwards `/api/*` to the API):

- **Explore & Book (`/`):** filter hotels by city, dates and guests with live availability,
  server-side pagination and a reservation modal (`POST /bookings`).
- **My Booking (`/bookings`):** look up a reservation by confirmation ID and cancel it
  (`POST /bookings/{id}/cancel`).
- **Admin Studio (`/admin`):** create, edit and delete hotels and configure room types, with
  `ProblemDetails` validation and conflict errors shown inline.

Run frontend unit tests with:

```bash
cd src/BookingHub.Web
npm test -- --watch=false
```

## Configuration

| Setting | Default | Description |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | – (required) | PostgreSQL connection string. Use user-secrets or env vars. |
| `Booking:MaxNights` | `30` | Maximum nights per booking (validated `1–365` on startup). |
| `Booking:FreeCancellationHours` | `48` | Hours before check-in day start when cancellation switches from free to a 1-night fee. |
| `Booking:CancellationHours` | `24` (base/Production), `0` (Development) | Hours before the end of the check-in day when cancellation closes. `0` preserves V1 behaviour. |
| `Database:AutoMigrate` | `true` (Dev/Prod), `false` (Testing) | Applies pending EF Core migrations on startup. |
| `Database:Seed` | `true` (Dev/Prod), `false` (Testing) | Seeds 10 Egyptian hotels when the `hotels` table is empty. |
| `OpenApi:Enabled` | `true` (Dev/Prod) | Exposes `/openapi/v1.json` and Scalar UI at `/scalar/v1`. |
| `DATABASE_URL` | – (optional fallback) | PostgreSQL URI (`postgresql://...`) automatically parsed on platforms like Railway. |
| `PORT` | `8080` | Automatically bound (`http://0.0.0.0:$PORT`) on Railway when `ASPNETCORE_URLS` is not set. |
| `HttpsRedirection:Enabled` | `false` | Enables ASP.NET Core HTTPS redirection in Production (keep `false` when TLS terminates at a reverse proxy). |
| `Cors:AllowedOrigins` | `http://localhost:4200`, `https://localhost:4200` | Allowed frontend origins. |

`BookingOptions` is bound with the Options pattern and validated on startup, so an invalid value
fails fast instead of surfacing on the first request.

## Tests

```bash
dotnet test tests/BookingHub.UnitTests/BookingHub.UnitTests.csproj
dotnet test tests/BookingHub.IntegrationTests/BookingHub.IntegrationTests.csproj
```

- **Unit tests:** xUnit + Shouldly covering Domain rules (`BookingPolicy`, `RoomAvailability`), Application services (`BookingService`, `HotelService`), and FluentValidation validators.
- **Integration tests:** `WebApplicationFactory<Program>` + Testcontainers PostgreSQL covering health checks, full booking lifecycle, concurrent overbooking prevention (`409`), double cancellation (`409`), hotel deletion guards (`204`/`409`), duplicate room types (`409`), hotel updates, validation errors, unknown entities, and max-nights rules. Every run starts from a fresh database container, so Docker must be running.

## Health Checks

| Endpoint | Purpose |
|---|---|
| `GET /health/live` | Liveness – the process is up. No dependency checks. |
| `GET /health/ready` | Readiness – checks PostgreSQL through EF Core. Returns `503` when the database is unreachable. |

## Logging

Serilog writes compact JSON to stdout. Every request log includes the request id, trace id, HTTP
method, path, status code, elapsed milliseconds, client IP and user agent. The same JSON stream is
ready for any container log collector.

## Endpoints

| Method | Route | Description | Status Codes |
|---|---|---|---|
| `GET` | `/hotels` | List all hotels | `200` |
| `GET` | `/hotels/{id}` | Get hotel by ID | `200`, `404` |
| `POST` | `/hotels` | Create a hotel | `201` (`Location`), `400` |
| `PUT` | `/hotels/{id}` | Update a hotel | `200`, `400`, `404` |
| `DELETE` | `/hotels/{id}` | Delete a hotel (cascades room types if no bookings exist) | `204`, `404`, `409` |
| `GET` | `/hotels/{id}/room-types` | List room types for a hotel | `200`, `404` |
| `POST` | `/hotels/{id}/room-types` | Add a room type to a hotel | `201` (`Location`), `400`, `404`, `409` |
| `PATCH` | `/hotels/{id}/room-types/{roomTypeId}/price` | Update a room type's nightly price | `200`, `400`, `404` |
| `GET` | `/hotels/search` | Search available hotels by `city`, `checkIn`, `checkOut`, `guests`, `page`, `pageSize` | `200`, `400` |
| `POST` | `/bookings` | Reserve a room type (`WeekendPricingPolicy`: +20% Fri/Sat) with `RoomInventory` `xmin` concurrency | `201` (`Location`), `400`, `404`, `409` |
| `GET` | `/bookings/{id}` | Get booking details | `200`, `404` |
| `POST` | `/bookings/{id}/cancel` | Cancel a booking (free > 48h, 1-night fee inside 48h, closed after cutoff) | `200`, `404`, `409` |
| `POST` | `/bookings/{id}/complete` | Mark a confirmed booking as completed | `200`, `404`, `409` |
| `GET` | `/health/live` | Liveness probe | `200` |
| `GET` | `/health/ready` | Readiness probe (PostgreSQL) | `200`, `503` |

## Deploy on Railway

`railway.json` and the 3-stage `Dockerfile` package the .NET 10 API together with the Angular 22 SPA (`wwwroot`), binding Railway's `PORT`, parsing `DATABASE_URL` automatically, running EF Core migrations and seed data on startup, and exposing:

- **Angular UI:** `/` (`/bookings`, `/admin`)
- **Scalar OpenAPI UI:** `/scalar/v1`
- **Health Checks:** `/health/live` and `/health/ready`

Add a **PostgreSQL** service in your Railway project and link `DATABASE_URL=${{Postgres.DATABASE_URL}}` to the BookingHub web service.

## Docker Image

The multi-stage `Dockerfile` builds with the .NET 10 SDK and runs on the Alpine ASP.NET runtime as
the built-in non-root `app` user (uid `1654`). The local image is about **197 MB**, below the
250 MB CI gate. `.dockerignore` keeps build outputs, the frontend, tests and docs out of the
build context.

```bash
docker build -t bookinghub-api:local .
docker run --rm --entrypoint id bookinghub-api:local   # uid=1654(app)
```

## CI

`.github/workflows/ci.yml` runs on every push and pull request to `main`:

1. restore, build in `Release`, run unit tests and integration tests (Testcontainers PostgreSQL)
2. build the Docker image and fail if it is 250 MiB or larger

See [docs/ci.md](docs/ci.md) for branch-protection steps.

## Key Design Notes

- **Dependency rule:** Domain has no NuGet packages, Application depends only on Domain,
  Infrastructure implements Application ports, and Api wires everything together.
- **Hotel deletion & bookings:** `Hotel → RoomType` uses `DeleteBehavior.Cascade` so deleting an
  unused hotel removes its owned room types cleanly, while `RoomType → Booking` uses
  `DeleteBehavior.Restrict` and `DELETE /hotels/{id}` returns `409 Conflict` if any booking exists,
  so reservation history is never silently destroyed.
- **Overbooking prevention:** `POST /bookings` locks the target `room_types` row inside a database
  transaction (`SELECT ... FOR UPDATE`) and checks peak per-night occupancy across
  `[CheckIn, CheckOut)` before inserting.
- **Validation & errors:** requests are validated with FluentValidation; every 4xx/5xx error
  returns RFC 7807 `ProblemDetails` without leaking stack traces.
