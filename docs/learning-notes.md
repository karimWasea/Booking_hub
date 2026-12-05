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

## V4 – CQRS + Mediator + Vertical Slices + Redis Cache (Tasks T31–T40)

### T31 · MiniMediator Deep Dive (How a Mediator Works Under the Hood)

Before adopting a production mediator library in T32, we built a self-contained ~78-line mediator in `src/BookingHub.Application/MiniMediator/MiniMediator.cs` so there is zero "magic" behind `ISender.Send(...)`.

#### 1. The Three Core Contracts
- **`IRequest<out TResponse>`:** A covariant marker interface implemented by every command or query to declare what response type it produces (e.g. `CreateBookingCommand : IRequest<Result<Guid>>`).
- **`IRequestHandler<in TRequest, TResponse>`** (`where TRequest : IRequest<TResponse>`): A single-method handler contract (`Task<TResponse> Handle(TRequest request, CancellationToken cancellationToken)`) that encapsulates exactly one use case.
- **`ISender`:** The single entry point (`Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)`) that decouples HTTP endpoints from concrete handler classes — endpoints never inject 10 different application services or handlers.

#### 2. What Happens Inside `MiniMediator.Send<TResponse>`
When a caller invokes `await sender.Send(new GetHotelByIdQuery(id), ct)`, notice a subtle C# generic constraint: the method signature only has a generic type parameter for **`TResponse`**, not **`TRequest`**. At compile time, the parameter `request` is typed as `IRequest<TResponse>`, so the concrete runtime type (`GetHotelByIdQuery`) is erased. To bridge that gap, `MiniMediator` combines **reflection** with **dependency injection** in four steps:

1. **Thread-safe closed-type caching (`ConcurrentDictionary`):**
   `MiniMediator` keeps a static `ConcurrentDictionary<(Type Request, Type Response), Type> HandlerTypes`. Using `(request.GetType(), typeof(TResponse))` as the key, `GetOrAdd` avoids repeating `MakeGenericType` on every HTTP request while remaining safe under concurrent ASP.NET Core traffic.
2. **Closing the open generic interface (`MakeGenericType`):**
   On a cache miss, `typeof(IRequestHandler<,>).MakeGenericType(key.Request, key.Response)` synthesizes the exact closed interface type at runtime — e.g. `IRequestHandler<GetHotelByIdQuery, Result<HotelResponse>>`.
3. **Resolving the handler through DI (`IServiceProvider.GetRequiredService`):**
   `serviceProvider.GetRequiredService(handlerType)` asks the current request's scoped DI container for the registered implementation. Because the container constructs the handler, every constructor dependency (`AppDbContext`, repositories, `IUnitOfWork`, policies, loggers) is injected automatically within the active HTTP scope. If nobody registered a handler for that request, `GetRequiredService` fails fast with `InvalidOperationException`.
4. **Dynamic invocation (`MethodInfo.Invoke`):**
   `handlerType.GetMethod(nameof(IRequestHandler<...>.Handle))!` fetches the `Handle` method metadata and calls `handleMethod.Invoke(handler, [request, cancellationToken])`. Because reflection returns `object?`, `MiniMediator` casts it back to `Task<TResponse>` and `await`s it.

#### 3. DI Registration via Assembly Scanning (`AddMiniMediator`)
Manually registering dozens of `services.AddTransient<IRequestHandler<X, Y>, XHandler>()` lines does not scale and is easy to forget. `MiniMediatorServiceCollectionExtensions.AddMiniMediator(params Assembly[] assemblies)` automates wiring at startup:
- Iterates `assemblies.SelectMany(a => a.GetTypes())` and filters for concrete classes (`type is { IsClass: true, IsAbstract: false }`).
- Inspects each class's implemented interfaces (`GetInterfaces()`) and matches closed generics whose `GetGenericTypeDefinition() == typeof(IRequestHandler<,>)`.
- Registers every `(handlerInterface, implementationType)` pair as **Transient** (`services.AddTransient`), allowing handlers to stay lightweight and stateless.
- Registers `ISender` → `MiniMediator` as **Scoped** (`services.AddScoped<ISender, MiniMediator>`). Using `Scoped` instead of `Singleton` is critical: `MiniMediator` captures `IServiceProvider`, and resolving EF Core-backed handlers from a root singleton provider would fail with a captive-dependency error.

#### 4. Reflection `MiniMediator` vs Production `Mediator.SourceGenerator` (T32)
Writing `MiniMediator` reveals both *how* mediator libraries dispatch messages and *why* reflection-based dispatch has real costs at scale. In T32 we switched production code to **`Mediator.Abstractions` + `Mediator.SourceGenerator` (v3.0.2)**:

| Dimension | `MiniMediator` (Reflection) | `Mediator.SourceGenerator` (Production) |
|---|---|---|
| **Dispatch mechanism** | Runtime `MakeGenericType` + `MethodInfo.Invoke` | Compile-time Roslyn-generated strongly typed dispatch & switch tables |
| **Allocations & return type** | `Task<TResponse>` + `object[]` args array per call | `ValueTask<TResponse>` (zero heap `Task` allocation on synchronous / L1 cache hits), no argument boxing |
| **Exception fidelity** | Synchronous throws inside `Invoke` get wrapped in `TargetInvocationException` | Direct method calls — clean stack traces, no reflection wrapper exceptions |
| **Native AOT & IL Trimming** | Unsafe — dynamic `MakeGenericType` and assembly scanning can break under trimming | Fully AOT- and trimming-friendly (all types wired statically at compile time) |
| **Error discovery** | Missing handler fails at runtime (`InvalidOperationException`) | Missing/ambiguous handlers caught at compile time via source generator diagnostics |
| **CQRS & pipeline support** | Basic `IRequest<T>` only | First-class `ICommand<T>`/`IBaseCommand`, `IQuery<T>`, `INotification` fan-out (`IPublisher`), and typed `IPipelineBehavior<,>` chains |

**Trade-off:** Source generation introduces a small compile-time codegen step and requires keeping `Mediator.Abstractions` and `Mediator.SourceGenerator` versions aligned, while generated files are less obvious until inspected. Building `MiniMediator` first turned the source generator from a black box into a clear compile-time optimization of the exact same pattern.

---

### T34 · Fast Read Side (Bypassing Change Tracking & Aggregate Hydration)

CQRS separates **write commands** (`CreateBookingCommand`, `CancelBookingCommand`, `UpdateHotelCommand`, etc., which load full tracked aggregates, enforce invariants, and return only `Result<Guid>`/`Result`) from **read queries** (`SearchHotelsQuery`, `GetHotelByIdQuery`, `GetAllHotelsQuery`, `GetRoomTypesQuery`, `GetBookingByIdQuery`).

- **Dedicated Read Ports:** Queries depend on `IHotelReadRepository` and `IBookingReadRepository` instead of write-side aggregate repositories (`IHotelRepository`, `IBookingRepository`).
- **Before (V3 — Shared Write Model on Reads):**
  - Read endpoints loaded tracked EF Core aggregate graphs (`Include(h => h.RoomTypes)`), instantiated domain entities, value objects (`Address`, `Money`, `DateRange`, `Email`), and strongly typed IDs.
  - EF Core allocated identity-map entries and original-value change-tracking snapshots for every materialized row, even though the request never called `SaveChangesAsync`.
  - Queries transferred all table columns over the wire and mapped aggregates into DTOs in C#, inflating CPU time, allocations, and GC pressure on hot endpoints like hotel search.
- **After (V4 — `AsNoTracking` Direct SQL Projections + `hotel_stats`):**
  - Read repositories run `.AsNoTracking()` queries with `.Select(...)` projections straight into flat, UI-shaped DTOs (`HotelResponse`, `HotelSearchItemResponse`, `RoomTypeResponse`, `BookingResponse`, `BookingNotificationData`).
  - EF Core generates narrower SQL `SELECT` lists containing only the columns required by the response, skips snapshot tracking entirely, and avoids allocating domain aggregates or value objects on the read path.
  - **Denormalized `hotel_stats` Read Table:** `IHotelStatsStore` + `UpdateHotelStatsHandler` (listening to `BookingCreatedNotification`) atomically increment per-hotel booking count and revenue on write, avoiding expensive live `COUNT(*)`/`SUM(...)` aggregations across the `bookings` table during read/analytics queries.
  - Combining `AsNoTracking` projections with L1/L2 `HybridCache` on `GetHotelByIdQuery` turns repeated hotel-detail fetches from PostgreSQL round-trips into sub-millisecond in-memory hits.

---

### T35–T40 · Pipeline Behaviors, Minimal APIs (REPR), Domain Events & HybridCache + Redis

#### 1. Pipeline Behavior Ordering (`Program.cs`)
Every request flowing through `ISender` executes an explicit outer-to-inner pipeline:

```text
Endpoint (REPR) ─► Mediator ─► LoggingBehavior ─► ValidationBehavior ─► CachingBehavior ─► TransactionBehavior ─► Handler
```

Why this exact order matters:
1. **`LoggingBehavior<TRequest, TResponse>` (T36 — Outermost):** Uses `TimeProvider.GetTimestamp()` to time the *entire* request lifecycle (including validation failures and cache hits). Logs only technical metadata — request name, elapsed ms, and `ErrorCode` on `IResult.IsFailure` — never sensitive payloads (guest emails, card numbers, passwords). Emits a warning whenever a request exceeds `500 ms`.
2. **`ValidationBehavior<TRequest, TResponse>` (T35):** Resolves `IValidator<TRequest>` (FluentValidation) and runs `ValidateAsync` before touching the cache, database, or handler. Invalid requests immediately short-circuit via `ResultFactory.Failure<TResponse>(...)` (`ErrorType.Validation` → `400 Bad Request`), guaranteeing invalid input never reaches business logic or wastes a transaction.
3. **`CachingBehavior<TRequest, TResponse>` (T40):** Runs *before* `TransactionBehavior` and the handler so cache hits return immediately without ever opening a database connection or transaction.
4. **`TransactionBehavior<TRequest, TResponse>` (T37 — Innermost):** Opens a database transaction only after validation succeeds and only for write commands.

#### 2. Why `TransactionBehavior` Only Wraps `IBaseCommand`
`TransactionBehavior` checks `if (message is not IBaseCommand) return await next(message, cancellationToken);`:
- **Read queries (`IQuery<T>`) never mutate state.** Wrapping reads in explicit `BEGIN` / `COMMIT` transactions adds unnecessary PostgreSQL round-trips, holds connection pool slots longer, and increases MVCC snapshot overhead for zero correctness gain.
- **Write commands (`ICommand<T>` / `ICommand`, which inherit `IBaseCommand`)** run inside a single `IUnitOfWorkTransaction`. If the handler throws or returns `IResult { IsFailure: true }`, the behavior rolls back automatically; on success it calls `CommitAsync`.
- **Post-commit domain event safety (T38):** `UnitOfWork` buffers domain events raised by aggregates and only invokes `MediatorDomainEventDispatcher` (`IPublisher.Publish`) **after** `CommitAsync` completes. Independent `INotificationHandler<BookingCreatedNotification>` handlers (`SendConfirmationEmailHandler`, `UpdateHotelStatsHandler`, and lifecycle log handlers) therefore only ever observe committed rows, and each handler catches/logs its own errors so a notification failure never turns a committed booking into a `500` error.

#### 3. Why `CachingBehavior` Never Caches Failures
In `CachingBehavior<TRequest, TResponse>`, a response is only written to `HybridCache` when `response is Result<TPayload> { IsSuccess: true, Value: not null } success`, and only the unwrapped `TPayload` (not the `Result<>` wrapper) is serialized:
- **Preventing negative-cache poisoning:** Caching a `404 NotFound`, `409 Conflict`, or transient database error would pin that failure in Redis/memory until TTL expiration — for example, a client querying a hotel milliseconds before it is created would keep getting `404` for 5 minutes even though the hotel now exists.
- **Clean cached payloads:** Storing raw DTOs (`HotelResponse`) instead of `Result<HotelResponse>` avoids serializer friction with private `Result` constructors and keeps Redis entries human-readable JSON.

#### 4. Minimal APIs & Vertical Slices — REPR Pattern (T32, T39)
- Replaced fat controllers (`HotelsController`, `BookingsController`) and monolithic services (`HotelService`, `BookingService`) with **Vertical Slices**:
  - Application slices under `src/BookingHub.Application/Features/{Hotels|Bookings}/{Feature}/{Command|Query, Validator, Handler}.cs`
  - API endpoints under `src/BookingHub.Api/Features/{Hotels|Bookings}/{Feature}/Endpoint.cs` implementing `IEndpoint`
- `EndpointExtensions.AddEndpoints()` scans the API assembly for `IEndpoint` classes and `MapEndpoints()` registers every route with explicit OpenAPI tags, summaries, descriptions, and `.Produces*` metadata.
- `ResultExtensions.ToHttpResult()` maps every domain `Error` (`Validation → 400`, `NotFound → 404`, `Conflict → 409`) to RFC 7807 `ProblemDetails` with `errorCode`.

#### 5. `HybridCache` + Redis (L1 + L2 + Stampede Protection — T40)
- `Microsoft.Extensions.Caching.Hybrid` (`HybridCache`) layers a fast **L1 in-process memory cache** (`LocalCacheExpiration = 1 min`) over a shared **L2 distributed Redis cache** (`Expiration = 5 min` for `GetHotelByIdQuery` under key `hotel:{id}`).
- **Stampede protection:** When a popular key expires under concurrent load, `HybridCache` coordinates in-flight requests for the same key so only one caller hits PostgreSQL while concurrent callers share the freshly populated value, eliminating thundering-herd spikes on the database.
- **Write-through invalidation:** Commands that mutate hotel details or room types (`UpdateHotelCommandHandler`, `DeleteHotelCommandHandler`, `AddRoomTypeCommandHandler`, `ChangeRoomTypePriceCommandHandler`) call `ICacheInvalidator.RemoveAsync(HotelCacheKeys.For(hotelId))` immediately after `SaveChangesAsync`, preventing stale reads across instances.
- **Graceful degradation:** If `ConnectionStrings:Redis` / `REDIS_URL` is not configured, `HybridCache` still functions seamlessly using its L1 in-memory store.

### What Was Hard / Trade-offs
- **Command-returns-ID vs HTTP `201` Payload:** Following strict CQRS (T33), `CreateBookingCommand` and `CreateHotelCommand` return `Result<Guid>`, never entities or full read DTOs. Endpoints like `CreateBookingEndpoint` follow up with `GetBookingByIdQuery` to compose the `201 Created` response body — one clean read-after-write round-trip that keeps command handlers completely decoupled from UI response shapes.
- **Generic Payload Unwrapping in `CachingBehavior`:** Because `IPipelineBehavior<TRequest, TResponse>` sees `TResponse` as `Result<HotelResponse>` rather than `HotelResponse` directly, `CachingBehavior` extracts the inner `TPayload` generic argument to call `HybridCache.GetAsync<TPayload>`/`SetAsync<TPayload>` cleanly without polluting cached entries with `Result<>` wrappers.
- **CI/CD Split Between Fast PR Gates and Full Merge Runs:** Keeping PR feedback snappy (`Lint & format check` with `-warnaserror` + `dotnet format analyzers`, Unit tests, non-E2E Integration tests, Angular/Vitest, and Docker `< 250 MiB` gate) while reserving E2E tests (`Category=E2E`), Cobertura code coverage reporting, automatic GitHub failure issues, and SMTP merge summary emails for merges to `main` balances developer velocity with production confidence.


## V5 – Modular Monolith (Tasks T41–T50)

### What I Learned
- **Physical Module Isolation (T41–T42):** Splitting BookingHub into four modules (`Catalog`, `Booking`, `Search`, `Notifications`) using a strict 5-project layout (`Domain`, `Application`, `Infrastructure`, `Contracts`, `Api`) makes accidental cross-context coupling a compile-time failure before tests even run.
- **Contract-Only Cross-Module Communication (T43–T44):** Moving `Booking` to call `ICatalogApi.GetRoomTypeAsync()` and `Catalog` to call `IBookingApi.HasBookingsForHotelAsync()` eliminated every cross-module SQL join and foreign key while preserving zero circular dependencies (modules reference only peer `*.Contracts`, never peer internals).
- **Point-in-Time Snapshots on Booking:** Storing `HotelId`, `HotelName`, `HotelCity`, and `RoomTypeName` directly on `booking.bookings` lets `GET /bookings/{id}` read exclusively from `booking` schema and keeps historical reservations accurate even if a hotel is later renamed.
- **Schema-per-Module & Independent Migrations (T45):** Configuring `HasDefaultSchema(...)` and `MigrationsHistoryTable("__EFMigrationsHistory", schema)` on `CatalogDbContext`, `BookingDbContext`, `SearchDbContext`, and `NotificationsDbContext` cleanly isolates database ownership inside a single PostgreSQL server, coordinated by `IModuleMigrationRunner` and `IModuleDataSeeder`.
- **In-Process Integration Event Bus (T46):** Introducing `IEventBus` (`InMemoryEventBus`) decoupled write modules (`Catalog`, `Booking`) from downstream consumers (`Search` read models + `hotel_stats`, `Notifications` email & delivery audit log), establishing the exact abstraction to back with RabbitMQ + Outbox/Inbox in V7.
- **Keyed Per-Module Transactions (T48):** Using `IModuleCommand.ModuleName` + .NET DI keyed services (`IUnitOfWorkResolver`) allowed one shared `TransactionBehavior<,>` in `BuildingBlocks.Application` to open transactions against the exact owning module's `DbContext` without referencing any module.
- **Automated Architecture Guardrails (T47):** Enforcing module boundaries, zero-NuGet Domain purity, BuildingBlocks neutrality, and `*.Contracts` event conventions with `NetArchTest.Rules` in CI turns architecture rules from documentation into executable contracts.
- **ADRs & C4 Diagrams (T50):** Writing six concise ADRs (`docs/adr/0001`–`0006`) and Mermaid C4 diagrams (`docs/architecture/c4-diagrams.md`) captured *why* key choices were made — especially keeping `RoomInventory` inside `Booking` for single-transaction `xmin` atomicity.

### What Was Hard / Trade-offs
- **C# Namespace vs Entity Naming (`Booking`):** Naming the module namespace `BookingHub.Modules.Booking.*` alongside the `Booking` aggregate entity causes C# to resolve unqualified `Booking` inside `Booking.Application`/`Booking.Infrastructure` to the enclosing namespace; using a crisp file-top alias (`using BookingEntity = BookingHub.Modules.Booking.Domain.Entities.Booking;`) kept ubiquitous language intact cleanly.
- **Read-Model Consistency Under Concurrency (`Search`):** Moving `GET /hotels/search` off `catalog.hotels`/`booking.room_inventories` onto `search.*` tables required atomic PostgreSQL `INSERT ... ON CONFLICT DO UPDATE` upserts in `SearchProjectionStore` and `HotelStatsStore` so concurrent bookings and cancellations keep `search.room_availabilities` accurate under parallel load.
- **Multi-Module EF Core Migrations & `HasPendingModelChanges`:** Maintaining four independent `DbContext`s means each schema carries its own migration set and snapshot; verifying `dbContext.Database.HasPendingModelChanges() == false` in every module's integration test catches snapshot drift immediately in CI.


## V6 – Keycloak + Multi-tenancy (T51–T60)

- **What I learned:**
  - Running Keycloak 26.1 with its own PostgreSQL database and auto-importing `infra/keycloak/realm.json` eliminates manual local setup.
  - Separating `Keycloak:Authority` (browser-facing `localhost:8082`) from `Keycloak:MetadataAddress` (Docker-internal `keycloak:8080`) makes OIDC discovery and browser PKCE login work seamlessly together inside Docker Compose.
  - Keycloak packs realm roles inside a nested JSON claim (`realm_access.roles`), so an `IClaimsTransformation` is essential to project them into standard `ClaimTypes.Role` claims for ASP.NET Core policies.
  - Defense-in-depth multi-tenancy combines three layers: `TenantResolutionMiddleware` (`ITenantContext` + Serilog `TenantId` scope), EF Core `SaveChangesInterceptor` + Global Query Filters (`ITenantOwned`), and PostgreSQL Row-Level Security (`ENABLE`/`FORCE ROW LEVEL SECURITY` driven by `set_config('app.tenant_id', ...)`).
  - Cross-module per-tenant pricing (`Search` applying `Tenants` `MarkupPercent`) stays decoupled through `Tenants.Contracts.ITenantSettingsApi` backed by `HybridCache`.
  - ASP.NET Core's `PartitionedRateLimiter` keyed by `tenant_id` protects the shared platform from noisy-neighbor tenants without penalizing other agencies.
- **What was tricky:**
  - `HttpResponse.WriteAsJsonAsync` overwrites `Content-Type` back to `application/json` unless `contentType: "application/problem+json"` is explicitly passed.
  - PostgreSQL superusers bypass RLS even with `FORCE ROW LEVEL SECURITY`, so proving RLS at the database engine level requires testing with a dedicated `NOSUPERUSER NOBYPASSRLS` role.
