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

## V3 – Tactical Domain-Driven Design (Tasks T21–T30)

### What I Learned
- **Ubiquitous Language & Event Storming (T21):** Writing `docs/ddd/glossary.md` (36 terms) and `docs/ddd/event-storming.md` before coding aligned naming across Domain, Application, Infrastructure, and Angular UI, and clarified the initial Bounded Contexts (`Catalog`, `Booking`, `Search`, `Identity`, `Notifications`).
- **Value Objects & Strongly Typed IDs (T22–T23):** Wrapping primitives into immutable `Money`, `DateRange`, `Address`, and `Email` records plus `readonly record struct` IDs (`HotelId`, `RoomTypeId`, `BookingId`, `RoomInventoryId`) eliminates primitive obsession and makes ID mix-ups a compile-time error.
- **Rich Aggregates & Encapsulation (T24–T25):** Moving setters to `private set`, exposing read-only collections backed by `_roomTypes`, and routing state changes through factory and command methods (`Hotel.Create`, `AddRoomType`, `ChangeRoomTypePrice`, `Booking.Create`, `Confirm`, `Cancel`, `Complete`) keeps business invariants impossible to bypass.
- **Domain Policies (T26):** Extracting `IPricingPolicy` (`WeekendPricingPolicy`: +20% on Friday/Saturday nights) and `ICancellationPolicy` (`StandardCancellationPolicy`: free until 48h before check-in, 1-night fee inside 48h, denied after cutoff) keeps commercial rules pure, injectable, and unit-testable without a database.
- **Domain Events After Commit (T27):** Raising events inside aggregate methods (`BookingCreatedDomainEvent`, `BookingConfirmedDomainEvent`, `BookingCancelledDomainEvent`, `BookingCompletedDomainEvent`, `HotelCreatedDomainEvent`) and buffering them in `UnitOfWork` until after `SaveChangesAsync` / `CommitAsync` guarantees rolled-back transactions never fire phantom side effects.
- **Domain `Result<T>` & `Error` (T28):** Consolidating `Result` and `Error` (`Validation`, `NotFound`, `Conflict`) into `BookingHub.Domain.Primitives` removes duplicate Application error types and maps every domain failure directly to RFC 7807 `ProblemDetails` with `errorCode`.
- **EF Core Fluent API Mapping (T29):** Mapping value objects with `OwnsOne`, typed IDs with value converters (`ValueGeneratedNever`), and `_roomTypes` with `PropertyAccessMode.Field` keeps `BookingHub.Domain` completely free of EF Core attributes and NuGet dependencies.
- **RoomInventory & PostgreSQL `xmin` Optimistic Concurrency (T30):** Replacing pessimistic row locks on `room_types` with a per-night `RoomInventory` aggregate backed by a unique `(RoomTypeId, Date)` index and PostgreSQL's `xmin` system column (`IsRowVersion()`) prevents overbooking under 20 concurrent bookings with `409 Conflict` on contention.

### What Was Hard / Trade-offs
- **Client-Generated UUIDv7 + EF Core Tracking:** Adding a new `RoomType` with `RoomTypeId.New()` to an existing tracked `Hotel` can cause EF Core to treat the child as `Modified` instead of `Added`; explicitly calling `AddRoomTypeAsync` alongside `hotel.AddRoomType` makes insertion unambiguous.
- **Owned Value Objects & Existing Column Names:** Mapping `Address` to `"City"`/`"Address"`, `DateRange` to `"CheckIn"`/`"CheckOut"`, and `Money` to `"PricePerNight"`/`"TotalPrice"` plus `"Currency"` preserves schema continuity from V2 while evolving to rich value objects.
- **Dynamic Weekend Pricing Across Backend & Angular:** Keeping the modal live quote in `BookingHub.Web` synchronized with `WeekendPricingPolicy` (+20% on UTC Friday/Saturday nights) ensures guests see the exact stay total before clicking reserve.
- **Full-Stack Railway Deployment:** Extending the multi-stage `Dockerfile` to bundle the tiny Angular 22 build into `wwwroot`, parsing Railway's `DATABASE_URL` URI format in `Infrastructure`, binding Railway's `PORT` env var, and supporting `/api/*` rewrite lets one container serve both the UI and API under the 250 MiB CI gate.
