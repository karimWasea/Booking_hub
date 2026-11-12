# BookingHub

A hotel booking backend built progressively from a simple CRUD API (**V1**) through Clean Architecture, DDD, CQRS, and Modular Monolith to Microservices on Kubernetes (**V10**).

See [docs/ROADMAP.md](docs/ROADMAP.md) for the full 10-version, 100-task learning roadmap, and [docs/learning-notes.md](docs/learning-notes.md) for version notes.

## V1 – Simple CRUD API (Tasks T01–T10)

V1 implements a complete single-project hotel booking REST API with EF Core, PostgreSQL, FluentValidation, RFC 7807 `ProblemDetails`, global exception handling, seed data, and Scalar OpenAPI documentation.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Docker](https://www.docker.com/products/docker-desktop/)
- Optional: `dotnet-ef` CLI (`dotnet tool install --global dotnet-ef`)

## Quick Start (5 Minutes)

### 1. Start PostgreSQL in Docker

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

Verify PostgreSQL is ready:

```bash
docker exec bookinghub-postgres pg_isready -U postgres -d bookinghub
```

Connect from pgAdmin or DBeaver using `localhost:5432`, database `bookinghub`, user `postgres`.

### 2. Configure the Connection String

Store the development connection string in .NET User Secrets (never commit passwords):

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" \
  "Host=localhost;Port=5432;Database=bookinghub;Username=postgres;Password=postgres" \
  --project src/BookingHub.Api
```

Alternatively, pass `ConnectionStrings__DefaultConnection` as an environment variable or use an uncommitted local `appsettings.Development.json`.

### 3. Run the API

```bash
dotnet run --project src/BookingHub.Api
```

In `Development`, startup automatically applies pending EF Core migrations and seeds **10 hotels across 3 cities** (`Cairo`, `Alexandria`, `Sharm El Sheikh`) with room types (`Single`, `Double`, `Suite`, etc.) when the `hotels` table is empty.

### 4. Try the Endpoints

- **Scalar OpenAPI UI:** `http://localhost:5241/scalar/v1`
- **OpenAPI JSON:** `http://localhost:5241/openapi/v1.json`
- **HTTP Requests File:** [BookingHub.http](BookingHub.http) (covers every endpoint and error scenario)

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
| `GET` | `/hotels/search` | Search available hotels by `city`, `checkIn`, `checkOut`, `guests`, `page`, `pageSize` | `200`, `400` |
| `POST` | `/bookings` | Reserve a room type (`totalPrice = nights × pricePerNight`) | `201` (`Location`), `400`, `404`, `409` |
| `GET` | `/bookings/{id}` | Get booking details | `200`, `404` |
| `POST` | `/bookings/{id}/cancel` | Cancel a confirmed booking before check-in | `200`, `404`, `409` |

## Key Design Notes

- **Hotel deletion & bookings:** `Hotel → RoomType` uses `DeleteBehavior.Cascade` so deleting an unused hotel removes its owned room types cleanly, while `RoomType → Booking` uses `DeleteBehavior.Restrict` and `DELETE /hotels/{id}` returns `409 Conflict` if any booking exists so reservation history is never silently destroyed.
- **Overbooking prevention:** `POST /bookings` locks the target `room_types` row inside a database transaction (`SELECT ... FOR UPDATE`) and checks peak per-night occupancy across `[CheckIn, CheckOut)` before inserting.
- **Validation & Errors:** All requests are validated via FluentValidation (`ValidationActionFilter`), and every 4xx/5xx error returns RFC 7807 `ProblemDetails` without leaking stack traces (`GlobalExceptionHandler`).
