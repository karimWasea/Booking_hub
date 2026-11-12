# BookingHub

A hotel booking backend built progressively from a simple CRUD API (**V1**) through Clean Architecture, DDD, CQRS, and Modular Monolith to Microservices on Kubernetes (**V10**).

See [docs/ROADMAP.md](docs/ROADMAP.md) for the full 10-version, 100-task learning roadmap.

## Current Status: V1 (Tasks T01–T05)

- **T01** – Solution (`BookingHub.sln`), `src/BookingHub.Api` (.NET 10 Web API with Controllers), Git setup, `.gitignore`, `.editorconfig`, and Scalar OpenAPI UI.
- **T02** – PostgreSQL 17 running in Docker with a named volume and connection string stored via .NET User Secrets.
- **T03** – `Hotel` entity, `AppDbContext`, and initial EF Core migration applied to PostgreSQL.
- **T04** – Hotels CRUD endpoints (`GET /hotels`, `GET /hotels/{id}`, `POST /hotels`, `PUT /hotels/{id}`, `DELETE /hotels/{id}`) using request/response DTOs.
- **T05** – `RoomType` entity (one-to-many with `Hotel`), `GET /hotels/{id}/room-types`, `POST /hotels/{id}/room-types`, and documented cascade delete behavior.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Docker](https://www.docker.com/products/docker-desktop/)
- EF Core CLI tool (`dotnet tool install --global dotnet-ef`)

## Getting Started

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

You can also connect from pgAdmin or DBeaver using `localhost:5432`, database `bookinghub`, user `postgres`.

### 2. Configure the Connection String

Store the development connection string in .NET User Secrets (never commit real passwords):

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" \
  "Host=localhost;Port=5432;Database=bookinghub;Username=postgres;Password=postgres" \
  --project src/BookingHub.Api
```

Alternatively, you can provide `ConnectionStrings__DefaultConnection` as an environment variable or place it in an uncommitted local `appsettings.Development.json`.

### 3. Apply EF Core Migrations

```bash
dotnet ef database update --project src/BookingHub.Api
```

### 4. Run the API & Explore OpenAPI

```bash
dotnet run --project src/BookingHub.Api
```

- OpenAPI document: `http://localhost:5241/openapi/v1.json`
- Scalar OpenAPI UI: `http://localhost:5241/scalar/v1`

## Design Notes (V1)

### Deleting a Hotel with Room Types (`DeleteBehavior.Cascade`)

In T05, deleting a hotel cascades to its `RoomType` records. At this stage of V1, `RoomType` is strictly owned by `Hotel` and has no independent lifecycle or booking references yet, so cascade delete keeps administration straightforward without leaving orphaned room types in the database. Once `Booking` records are introduced (T07+), this behavior should be revisited (e.g., restricting deletion when bookings exist or switching to soft delete) to preserve reservation history.
