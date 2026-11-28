# Learning Notes

## V1 – Simple CRUD API (Tasks T01–T10)

### What I Learned
- **ASP.NET Core + .NET 10 OpenAPI & Scalar:** `Microsoft.AspNetCore.OpenApi` + `Scalar.AspNetCore` gives a clean interactive UI (`/scalar/v1`) without Swashbuckle boilerplate.
- **EF Core + PostgreSQL Migrations:** Modeling entities with Fluent API constraints (`CK_hotels_stars`, `CK_bookings_dates`, unique index `(HotelId, Name)`, `HasPrecision(18, 2)`, string enum conversion) keeps database invariants intact alongside application validation.
- **DTO Separation:** Keeping request/response DTOs separate from EF Core entities avoids over-posting, prevents circular serialization issues, and keeps OpenAPI schemas explicit.
- **Availability & Half-Open Intervals `[CheckIn, CheckOut)`:** Modeling hotel stays as half-open date intervals (`b.CheckIn < checkOut && b.CheckOut > checkIn`) lets one guest check out on the same day another checks in, and checking peak per-night occupancy across overlapping stays avoids false conflicts when two non-overlapping bookings fall inside a longer search window.
- **Concurrency on Booking Creation:** Using `SELECT ... FOR UPDATE` on the `room_types` row inside a transaction serializes concurrent bookings for the same room type in V1 before introducing explicit per-date `RoomInventory` with `xmin` optimistic concurrency in V3.
- **Unified Error Format (RFC 7807):** Combining FluentValidation via a global `IAsyncActionFilter`, `AddProblemDetails`, `UseStatusCodePages`, and `IExceptionHandler` ensures every validation, conflict, not-found, and unexpected 500 error returns consistent `ProblemDetails` without leaking stack traces.

### What Was Hard / Trade-Offs
- **Deleting a Hotel (`DeleteBehavior.Cascade` vs `Restrict`):** In T05, cascading `Hotel → RoomType` made sense because room types are owned by the hotel and have no independent lifecycle. Once `Booking` was added in T07, blindly cascading to bookings would erase financial/reservation history, so `RoomType → Booking` was set to `DeleteBehavior.Restrict` and `DELETE /hotels/{id}` explicitly returns `409 Conflict` when bookings exist.
- **Empty Query Parameters & Model Binding:** Handling `GET /hotels/search?city=&checkIn=&checkOut=&guests=` required making `Guests`, `Page`, and `PageSize` nullable (`int?`) so empty query values bind cleanly to `null` and fall back to defaults instead of triggering premature binding failures.
- **EF Core LINQ vs `DateOnly.DayNumber`:** `DateOnly.DayNumber` cannot be pushed down inside arbitrary SQL projections, so search availability filters in SQL while exact per-night `AvailableCount` and `Nights` calculations run cleanly in C# on the paged results.
- **Never Leaking Stack Traces in Development:** Passing `Exception` into `ProblemDetailsContext` or relying on default developer exception middleware can expose internal details; logging the exception server-side in `GlobalExceptionHandler` and writing a sanitized `ProblemDetails` body guarantees 500 responses never leak stack traces.

## V2 – Clean Architecture + Docker + Tests + CI (Tasks T11–T20)

### What I Learned
- **The dependency rule:** `Domain` has no project or NuGet references, `Application` depends only on `Domain`, `Infrastructure` implements Application ports, and `Api` is the composition root. The compiler now enforces the direction of dependencies.
- **Thin controllers:** `HotelService` and `BookingService` own the use cases. Controllers only translate HTTP to service calls and service results to `ProblemDetails`/status codes.
- **Result objects vs exceptions:** Expected failures (not found, conflict, validation) are returned as `Result<T>`/`ServiceError`. Unexpected failures still go through the global exception handler. This keeps business outcomes explicit and testable.
- **Repositories on top of EF:** EF Core already is a repository + unit of work. The extra interfaces are justified here because search and row-locking queries are non-trivial, and because services must not depend on EF Core. See `docs/repository-and-unit-of-work.md`.
- **Options pattern:** `BookingOptions` is bound from configuration, validated on startup, and used by `BookingService` for max nights and cancellation hours. Secrets stay in user-secrets or environment variables.
- **Unit tests:** Pure domain rules (`RoomAvailability`, `BookingPolicy`) are tested without a database. Half-open intervals `[CheckIn, CheckOut)` and the cancellation deadline boundary were the most valuable cases.
- **Integration tests:** `WebApplicationFactory<Program>` + Testcontainers PostgreSQL exercise the real HTTP pipeline, EF Core queries and migrations. A fresh container per test run means the database starts clean.
- **Docker:** The multi-stage build restores only the API project graph first for layer caching, publishes framework-dependent output, and runs as the built-in non-root `app` user on the Alpine ASP.NET runtime.
- **CI:** GitHub Actions restores, builds in Release, runs unit and integration tests, uploads TRX results, and builds the Docker image with a size gate.
- **Observability:** Serilog writes compact JSON to stdout and the request-logging middleware adds `RequestId`, `TraceId`, client IP, user agent, status code and elapsed milliseconds. `/health/live` is liveness only; `/health/ready` checks PostgreSQL through EF Core.

### What Was Hard / Trade-offs
- **Preserving V1 behaviour while moving logic:** The capacity validation had to keep its `Guests` ModelState key, and the cancellation messages had to remain compatible. A small `ServiceError`/`ToActionResult` mapping layer made this explicit.
- **Where to put the availability query:** The SQL filtering must stay in Infrastructure for performance, but the per-room-type availability calculation is a domain rule. The repository returns hotels plus overlapping date ranges; `HotelService` and `RoomAvailability` do the rest.
- **Transactions across repositories:** `IUnitOfWorkTransaction` wraps `IDbContextTransaction` so Application can open, commit or roll back without referencing EF Core. Returning early from `BookingService.CreateAsync` disposes the transaction and rolls back automatically.
- **Cancellation hours and V1 compatibility:** With `CancellationHours = 0`, the deadline is the end of the check-in day, which preserves the V1 rule. With `24`, it closes at the start of the check-in day. The boundary is `>=` so the exact deadline is closed.
- **Docker image size:** The Alpine ASP.NET runtime keeps the image around 197 MB locally. The CI job fails if it reaches 250 MiB.
- **Local execution environment:** On this Windows machine, an Application Control policy blocks locally built unsigned assemblies. The tests were therefore executed in a Linux `dotnet/sdk:10.0` container (unit tests directly, integration tests with the Docker socket and `TESTCONTAINERS_HOST_OVERRIDE=host.docker.internal`). CI runs the same commands on Ubuntu, where the runner provides Docker.
