# BookingHub – Learning Roadmap: 10 Versions, 100 Tasks

From a **simple API** to a **modular monolith** to **microservices**.
Level path: **Junior → Mid → Senior → Lead**

---

## 0. How to use this roadmap

- Do the versions **in order**. Each version builds on the one before.
- Each version has **10 tasks**. Each task has a **user story** and **"Done when"** checks.
- At the end of every version: merge to `main` and create a Git tag (`v1.0`, `v2.0`, … `v10.0`).
- Write a short note at the end of every version in `docs/learning-notes.md`: what you learned and what was hard.
- One task takes about 0.5 to 2 days, so the whole roadmap is about 4 to 6 months of side-project time.

### The 10 versions at a glance

| Ver | Name | Architecture | Main topics | Level |
|---|---|---|---|---|
| V1 | Simple CRUD API | 1 project | REST, EF Core, PostgreSQL | Junior |
| V2 | Clean Architecture | 4 layers | Layers, tests, Docker, first CI | Junior → Mid |
| V3 | DDD Tactical | Clean + rich domain | Aggregates, Value Objects, Domain Events | Mid |
| V4 | CQRS + Mediator | Vertical slices | Mediator, pipeline behaviors, Redis cache | Mid |
| V5 | Modular Monolith | Modules + schemas | Module boundaries, contracts, architecture tests | Mid → Senior |
| V6 | Security + Multi-tenancy | Modular monolith | Keycloak, JWT, roles, tenant isolation | Senior |
| V7 | Messaging + Integration | Modular monolith + broker | RabbitMQ, Outbox/Inbox, webhooks | Senior |
| V8 | Providers + Search | Modular monolith + ES | Anti-corruption layer, Polly, Redis offers, Elasticsearch | Senior |
| V9 | Saga + Payments + Observability | Modular monolith | Saga, compensation, OpenTelemetry, k6 | Senior |
| V10 | Microservices | Services + gateway | YARP, service extraction, CI/CD, Kubernetes | Senior → Lead |

### User roles used in the stories

- **Guest** – a traveler who searches and books hotels
- **Agent** – an employee of a travel agency (the tenant) who books for customers
- **Tenant Admin** – the manager of a travel agency
- **Platform Admin** – the owner of the whole platform
- **Developer / DevOps** – you, for technical stories

### Tech stack

.NET 10, ASP.NET Core, EF Core + Npgsql, PostgreSQL, Redis, RabbitMQ, Keycloak, Elasticsearch + Kibana, Docker, GitHub Actions, xUnit, Testcontainers, .NET Aspire, YARP, OpenTelemetry.

> [!WARNING]
> **License notes:** MediatR (v13+), AutoMapper and MassTransit (v9+) are now **commercial**. Free options: the **Mediator** (source-generator) library or your own mediator, **Mapperly** or manual mapping, **Wolverine** or MassTransit v8.

---

# V1 – Simple CRUD API (Tasks 1–10)

**Level:** Junior
**Goal:** a working hotel booking API in **one project**. No patterns yet, just make it work.

```text
[Client] → [BookingHub.Api (Controllers + EF Core)] → [PostgreSQL]
```

**You learn:** REST, HTTP status codes, EF Core, migrations, DTOs, validation, OpenAPI.

**Epic stories:**
- As a Platform Admin, I want to manage hotels and rooms, so that guests have something to book.
- As a Guest, I want to search and book a room, so that my stay is reserved.

---

**T01 · Create the solution and Git repo**
- **Story:** As a developer, I want a .NET solution with a Web API project in Git, so that I can track every change.
- **Done when:**
  - `BookingHub.sln` and `src/BookingHub.Api` exist
  - `.gitignore`, `README.md` and `.editorconfig` are added
  - The API runs and shows the OpenAPI UI (Scalar or Swagger)

**T02 · Run PostgreSQL in Docker**
- **Story:** As a developer, I want PostgreSQL running in Docker, so that I don't install a database on my machine.
- **Done when:**
  - `docker run` starts Postgres with a named volume
  - The connection string is in `appsettings.Development.json` or user-secrets (never commit passwords)
  - You can connect with pgAdmin or DBeaver

**T03 · Add the Hotel entity and EF Core**
- **Story:** As a developer, I want a `Hotel` table created by EF Core migrations, so that the database schema is versioned in code.
- **Done when:**
  - `Hotel` (Id, Name, City, Address, Stars, Description) and `AppDbContext` exist
  - The first migration is created and applied
  - The table exists in Postgres

**T04 · Hotels CRUD**
- **Story:** As a Platform Admin, I want to create, edit, delete and list hotels, so that guests can find them.
- **Done when:**
  - `GET /hotels`, `GET /hotels/{id}`, `POST`, `PUT`, `DELETE` work
  - Correct codes: 200, 201 + Location header, 204, 404
  - Request and response DTOs are used (never return the entity directly)

**T05 · Room types**
- **Story:** As a Platform Admin, I want to add room types (Single, Double, Suite) with capacity, price per night and count, so that guests can choose a room.
- **Done when:**
  - `RoomType` is one-to-many with `Hotel`
  - `POST /hotels/{id}/room-types` and `GET /hotels/{id}/room-types` work
  - Deleting a hotel also handles its rooms (cascade or block, your choice; write down why)

**T06 · Simple hotel search**
- **Story:** As a Guest, I want to search hotels by city, dates and number of guests, so that I only see hotels that fit me.
- **Done when:**
  - `GET /hotels/search?city=&checkIn=&checkOut=&guests=` works
  - Only room types with enough capacity are returned
  - Paging works (`page`, `pageSize`) and returns a total count

**T07 · Create a booking**
- **Story:** As a Guest, I want to book a room type for my dates, so that my stay is reserved.
- **Done when:**
  - `POST /bookings` returns 201 with the booking id and total price (nights × price)
  - Check-out must be after check-in, and check-in cannot be in the past
  - If no rooms are left for those dates, return 409 Conflict

**T08 · View and cancel a booking**
- **Story:** As a Guest, I want to see my booking and cancel it, so that I can change my plans.
- **Done when:**
  - `GET /bookings/{id}` works
  - `POST /bookings/{id}/cancel` sets the status to `Cancelled`
  - You cannot cancel a booking after check-in, or one that is already cancelled (return 400 or 409)

**T09 · Validation and error handling**
- **Story:** As an API user, I want clear error messages in one standard format, so that I know what I did wrong.
- **Done when:**
  - FluentValidation (or DataAnnotations) checks all requests
  - Errors use **ProblemDetails** (RFC 7807)
  - A global exception handler returns 500 without leaking stack traces

**T10 · Seed data, `.http` file and README**
- **Story:** As a new developer, I want sample data and ready-made requests, so that I can try the API in 5 minutes.
- **Done when:**
  - Seed: 10 hotels in 3 cities, with room types
  - A `BookingHub.http` file has requests for every endpoint
  - The README explains how to run the project → **tag `v1.0`**

---

# V2 – Clean Architecture + Docker + Tests + CI (Tasks 11–20)

**Level:** Junior → Mid
**Goal:** the same features, but **well-structured, tested, containerized** and checked by **CI** on every push.

```text
Api → Application → Domain
          ↑
   Infrastructure (EF Core, Postgres)
```

**You learn:** the dependency rule, separation of concerns, unit and integration tests, Dockerfile, docker-compose, GitHub Actions.

**Epic story:** As a developer, I want a clean and tested codebase, so that I can add features without breaking old ones.

---

**T11 · Split into layers**
- **Story:** As a developer, I want Domain, Application, Infrastructure and Api projects, so that business logic does not depend on frameworks.
- **Done when:**
  - 4 projects exist, and Domain has **zero** NuGet dependencies
  - References only point inward (Api → Application → Domain; Infrastructure → Application)
  - All V1 features still work

**T12 · Application services and mapping**
- **Story:** As a developer, I want controllers to be thin, so that business logic is in one testable place.
- **Done when:**
  - `HotelService` and `BookingService` live in Application
  - Controllers only call services and map the result to HTTP
  - Mapping is manual or uses Mapperly (no AutoMapper)

**T13 · Repository and Unit of Work interfaces**
- **Story:** As a developer, I want data-access interfaces in Application and implementations in Infrastructure, so that I can swap or mock the database.
- **Done when:**
  - `IHotelRepository`, `IBookingRepository` and `IUnitOfWork` exist
  - EF Core implementations are in Infrastructure
  - A note in `docs/` explains when a repository on top of EF is useful and when it isn't

**T14 · Configuration and the Options pattern**
- **Story:** As DevOps, I want all settings to come from configuration and environment variables, so that the same build runs in every environment.
- **Done when:**
  - Typed options (`BookingOptions`: max nights, cancellation hours) are validated on startup
  - `Development` and `Production` appsettings exist
  - Secrets come from environment variables or user-secrets only

**T15 · Unit tests**
- **Story:** As a developer, I want unit tests for the booking rules, so that I know the rules work.
- **Done when:**
  - An xUnit test project exists, with FluentAssertions or Shouldly
  - Tests cover overlapping dates, price calculation and cancellation rules
  - At least 15 tests pass

**T16 · Integration tests with Testcontainers**
- **Story:** As a developer, I want API tests against a real PostgreSQL, so that I can trust my queries and migrations.
- **Done when:**
  - `WebApplicationFactory` and a Testcontainers PostgreSQL container are used
  - Tests cover: create hotel → search → book → cancel
  - Each test run starts from a clean database

**T17 · Dockerfile for the API**
- **Story:** As DevOps, I want the API as a small Docker image, so that it runs the same everywhere.
- **Done when:**
  - A multi-stage Dockerfile (sdk → aspnet runtime)
  - The container runs as a non-root user
  - The image is smaller than 250 MB, and `.dockerignore` is added

**T18 · docker-compose for the full stack**
- **Story:** As a developer, I want one command to start everything, so that setup is easy.
- **Done when:**
  - `docker compose up` starts api, postgres and pgadmin
  - Postgres has a healthcheck, and the api waits for it (`depends_on: condition`)
  - Migrations run on startup in Development only

**T19 · GitHub Actions CI**
- **Story:** As a developer, I want every push and PR to be built and tested automatically, so that broken code never reaches main.
- **Done when:**
  - `.github/workflows/ci.yml` runs restore, build and test (including Testcontainers)
  - The PR is blocked if CI fails (branch protection)
  - A CI badge is in the README

**T20 · Logging and health checks**
- **Story:** As DevOps, I want structured logs and a health endpoint, so that I can monitor the app.
- **Done when:**
  - Serilog writes JSON logs to the console
  - `/health/live` and `/health/ready` exist (ready also checks Postgres)
  - Each request log has a request id and duration → **tag `v2.0`**

---

# V3 – Domain-Driven Design, Tactical (Tasks 21–30)

**Level:** Mid
**Goal:** move from an "anemic model" (only getters and setters) to a **rich domain model** that protects its own rules.

```text
Domain:  Aggregates (Hotel, Booking, RoomInventory)
         Value Objects (Money, DateRange, Address)
         Domain Events, Domain Services, Result<T>
```

**You learn:** ubiquitous language, bounded contexts, aggregates, invariants, value objects, domain events, optimistic concurrency.

**Epic story:** As a business owner, I want booking rules to be impossible to break in code, so that we never overbook or lose money.

---

**T21 · Ubiquitous language and event storming**
- **Story:** As a team, we want the same words in code and in conversations, so that there is no confusion.
- **Done when:**
  - `docs/ddd/glossary.md` lists 20+ terms (Hotel, RoomType, Stay, Booking, Hold, Offer, Tenant…)
  - An event storming board (Miro, or a photo) lists the domain events
  - A first draft of the bounded contexts exists: Catalog, Booking, Search, Identity, Notifications

**T22 · Value objects**
- **Story:** As a developer, I want `Money`, `DateRange`, `Address` and `Email` as value objects, so that invalid values cannot exist.
- **Done when:**
  - They are immutable and compared by value (records)
  - `DateRange` rejects `end <= start` and has `Nights` and `Overlaps()`
  - `Money` rejects adding different currencies, and unit tests cover all of them

**T23 · Base classes and strongly typed IDs**
- **Story:** As a developer, I want `Entity`, `AggregateRoot` and typed IDs (`HotelId`, `BookingId`), so that I can't mix up IDs.
- **Done when:**
  - `AggregateRoot` holds a list of domain events
  - Typed IDs are `readonly record struct`
  - Passing a `HotelId` where a `BookingId` is expected does not compile

**T24 · Hotel aggregate**
- **Story:** As a Platform Admin, I want hotel rules enforced (unique room-type names, valid star rating), so that the data is always correct.
- **Done when:**
  - Setters are private, and changes go through methods (`Rename()`, `AddRoomType()`, `ChangePrice()`)
  - Invariants throw or return errors when broken
  - Domain unit tests run without any database

**T25 · Booking aggregate and state machine**
- **Story:** As a Guest, I want my booking to follow clear steps (Pending → Confirmed → Cancelled or Completed), so that its status is always right.
- **Done when:**
  - `Booking.Create()`, `Confirm()`, `Cancel(now, policy)` and `Complete()` exist
  - Wrong transitions are rejected (for example, confirming a cancelled booking)
  - The total price is computed inside the aggregate

**T26 · Domain services and policies**
- **Story:** As a Tenant Admin, I want weekend prices and cancellation fees, so that pricing matches the business.
- **Done when:**
  - `IPricingPolicy` (weekend +20%) and `ICancellationPolicy` (free until 48h before, then 1 night fee) exist
  - The policies are injected into aggregate methods and are not inside controllers
  - Unit tests cover the edge cases

**T27 · Domain events**
- **Story:** As a developer, I want aggregates to raise events like `BookingCreated` and `BookingCancelled`, so that side effects stay out of the aggregate.
- **Done when:**
  - Events are raised inside the aggregate methods
  - A dispatcher publishes them **after** `SaveChanges` succeeds
  - One handler logs "Booking X created"

**T28 · Result pattern and domain errors**
- **Story:** As an API user, I want business errors to return clear 4xx codes, not 500, so that I can fix my request.
- **Done when:**
  - `Result` / `Result<T>` and an `Error` (code, message, type) exist
  - Error types map to HTTP codes (Validation → 400, NotFound → 404, Conflict → 409)
  - No exceptions are used for normal business failures

**T29 · EF Core mapping for DDD**
- **Story:** As a developer, I want EF Core to save my rich model without breaking encapsulation, so that the domain stays clean.
- **Done when:**
  - Value objects are mapped as **owned types** or complex types
  - Typed IDs use value converters, and collections use backing fields
  - Domain classes have no EF attributes (Fluent API configurations only)

**T30 · Room inventory and optimistic concurrency**
- **Story:** As a business owner, I want to never sell the same last room twice, so that guests are never overbooked.
- **Done when:**
  - A `RoomInventory` aggregate holds available rooms per date per room type
  - Optimistic concurrency uses Postgres `xmin`, and a conflict returns 409
  - A test with 20 parallel bookings for the last room gives exactly 1 success → **tag `v3.0`**

---

# V4 – CQRS + Mediator (Tasks 31–40)

**Level:** Mid
**Goal:** split **writes (commands)** from **reads (queries)**, organize code by **feature**, and add cross-cutting **pipeline behaviors**.

```text
Endpoint → Mediator → [Validation → Logging → Transaction] → Handler
Commands: change state (EF Core, aggregates)
Queries:  read fast (Dapper or EF projections, Redis cache)
```

**You learn:** CQRS, the mediator pattern, pipeline behaviors, vertical slices, Minimal APIs, Redis caching.

**Epic story:** As a developer, I want each feature in one folder with clear commands and queries, so that the code is easy to find and change.

---

**T31 · Build your own mini mediator**
- **Story:** As a developer, I want to write a tiny mediator myself, so that I understand what the libraries do.
- **Done when:**
  - `IRequest<T>`, `IRequestHandler<,>` and `ISender.Send()` exist
  - Handlers are registered by assembly scanning
  - Write ~1 page in your notes on how it works (reflection, DI)

**T32 · Switch to a mediator library and vertical slices**
- **Story:** As a developer, I want a production-ready mediator and feature folders, so that the code scales.
- **Done when:**
  - The `Mediator` source-generator library is used (or a licensed MediatR)
  - The folder layout is `Features/Bookings/CreateBooking/{Command, Handler, Validator, Endpoint}.cs`
  - The old services are removed

**T33 · Commands**
- **Story:** As a Guest, I want to create and cancel bookings through commands, so that every write goes through one clear path.
- **Done when:**
  - `CreateBookingCommand`, `CancelBookingCommand`, `CreateHotelCommand` and `AddRoomTypeCommand` exist
  - Handlers load the aggregate, call a domain method and save
  - Commands return `Result<Id>` and never return entities

**T34 · Queries and a fast read side**
- **Story:** As a Guest, I want search results to load fast, so that I don't wait.
- **Done when:**
  - `SearchHotelsQuery` and `GetBookingByIdQuery` read with Dapper or `AsNoTracking` projections
  - Read DTOs are shaped for the UI, not like the domain
  - Response time is measured before and after

**T35 · Validation behavior**
- **Story:** As a developer, I want validation to run automatically before every handler, so that I never forget it.
- **Done when:**
  - `ValidationBehavior<TRequest, TResponse>` runs FluentValidation
  - An invalid request never reaches the handler
  - A failure returns a Result error, which becomes 400

**T36 · Logging and performance behavior**
- **Story:** As DevOps, I want every command and query logged with its duration, so that I can find slow features.
- **Done when:**
  - Logs include the request name, duration and success or failure
  - Requests slower than 500 ms are logged as a warning
  - No sensitive data (card numbers, passwords) is logged

**T37 · Transaction behavior**
- **Story:** As a developer, I want each command to run in a single transaction, so that data is never half-saved.
- **Done when:**
  - `ICommand` vs `IQuery` marker interfaces exist
  - The transaction behavior only wraps commands
  - Domain events are dispatched after the commit

**T38 · Domain event handlers through the mediator**
- **Story:** As a Guest, I want an email after booking, so that I have a confirmation.
- **Done when:**
  - The `BookingCreated` notification is handled by `SendConfirmationEmailHandler` (fake email sender, which logs)
  - A second handler updates a `HotelStats` read table
  - Handlers are independent of each other

**T39 · Minimal APIs (REPR pattern)**
- **Story:** As a developer, I want one endpoint per feature (Request → Endpoint → Response), so that controllers don't grow huge.
- **Done when:**
  - Controllers are replaced by Minimal API endpoint classes (`IEndpoint`) that register automatically
  - Endpoints are grouped, with OpenAPI tags and descriptions
  - All integration tests still pass

**T40 · Redis cache for queries**
- **Story:** As a Guest, I want hotel details to load instantly, so that browsing feels fast.
- **Done when:**
  - Redis is added to docker-compose, and `HybridCache` (or `IDistributedCache`) is used
  - A caching behavior applies to queries that implement `ICacheableQuery`
  - Updating a hotel removes its cache entry → **tag `v4.0`**

---

# V5 – Modular Monolith (Tasks 41–50)

**Level:** Mid → Senior
**Goal:** turn the app into **independent modules** inside one deployable host. Each module has its own schema and a public contract.

```text
┌──────────────────── Host ─────────────────────┐
│ Catalog │ Search │ Booking │ Notifications │ … │
│   └──── only via *.Contracts + events ────┘    │
└──────────────────────┬─────────────────────────┘
               PostgreSQL (schema per module)
```

**You learn:** module boundaries, the public API of a module, schema per module, in-process integration events, architecture tests, ADRs.

**Epic story:** As a developer, I want modules that don't know each other's internals, so that later I can move any module to a microservice.

---

**T41 · Module design document**
- **Story:** As an architect, I want module boundaries written down, so that the team agrees before coding.
- **Done when:**
  - `docs/architecture/modules.md` lists each module's responsibility, data, commands, queries and events
  - A context map shows the relations between modules
  - Modules: Catalog, Search, Booking, Notifications (Tenants, Providers and Payments come later)

**T42 · Module project structure and host**
- **Story:** As a developer, I want each module in its own projects, so that boundaries are physical.
- **Done when:**
  - Each module has `X.Domain`, `X.Application`, `X.Infrastructure`, `X.Contracts` and `X.Api` (or a single `X` project plus `X.Contracts`)
  - The host calls `builder.AddCatalogModule()` and the others
  - Each module registers its own endpoints, DI and DbContext

**T43 · Move hotels to the Catalog module**
- **Story:** As a Platform Admin, I want hotel management to work exactly as before, after the move.
- **Done when:**
  - Hotel and RoomType code lives only in Catalog
  - Catalog exposes `ICatalogApi` in `Catalog.Contracts` (for example `GetRoomTypePrice()`)
  - All tests pass

**T44 · Move bookings to the Booking module**
- **Story:** As a Guest, I want booking to work the same, while Booking only talks to Catalog through its contract.
- **Done when:**
  - Booking references **only** `Catalog.Contracts`
  - There are no joins across modules in SQL
  - RoomInventory moves to Booking (or to its own Inventory module; write an ADR)

**T45 · Schema per module**
- **Story:** As a developer, I want each module to own its tables, so that no module reads another module's data.
- **Done when:**
  - Separate DbContexts exist, with `HasDefaultSchema("catalog")`, `"booking"` and so on
  - Each module has its own migrations history table
  - A script or startup step migrates all modules

**T46 · In-process integration events**
- **Story:** As a developer, I want modules to react to each other's events, so that they stay loosely coupled.
- **Done when:**
  - The `HotelCreatedIntegrationEvent` is defined in `Catalog.Contracts`
  - Search consumes it and builds its own read model table
  - An in-memory event bus (interface `IEventBus`) can be swapped for RabbitMQ later

**T47 · Architecture tests**
- **Story:** As a tech lead, I want the build to fail if someone breaks module boundaries, so that the architecture stays clean.
- **Done when:**
  - NetArchTest or ArchUnitNET tests check that no module references another module's internals
  - They also check that Domain does not reference Infrastructure
  - The tests run in CI

**T48 · BuildingBlocks shared kernel**
- **Story:** As a developer, I want common code (Entity, Result, behaviors, event bus) in one place, so that modules don't duplicate it.
- **Done when:**
  - `BuildingBlocks.Domain`, `.Application` and `.Infrastructure` exist
  - They contain only technical, generic code (no business logic)
  - All modules use them

**T49 · Tests per module**
- **Story:** As a developer, I want every module to have its own unit and integration tests, so that modules can be tested alone.
- **Done when:**
  - Test projects exist per module (`Catalog.UnitTests`, `Booking.IntegrationTests`…)
  - A shared test fixture provides Postgres and Redis containers
  - CI runs all of them in parallel

**T50 · ADRs and C4 diagrams**
- **Story:** As a new team member, I want to read why decisions were made, so that I understand the system fast.
- **Done when:**
  - `docs/adr/` has at least 5 ADRs (modular monolith, schema per module, mediator choice, event bus, Redis)
  - C4 diagrams exist (Context, Container, Component) in Mermaid or Structurizr
  - The README links to them → **tag `v5.0`**

---

# V6 – Keycloak + Multi-tenancy (Tasks 51–60)

**Level:** Senior
**Goal:** a secure platform where **many travel agencies (tenants)** share one system, and **no tenant can see another tenant's data**.

```text
Client → (login) Keycloak → JWT {sub, roles, tenant_id}
Client → Host [JWT validation → TenantMiddleware → EF global filter]
```

**You learn:** OAuth2 and OpenID Connect, JWT, Keycloak realms, clients and roles, the Admin API, policies, tenant resolution, query filters, Postgres row-level security, rate limiting.

**Epic stories:**
- As a Platform Admin, I want to onboard travel agencies, so that they can use the platform.
- As a Tenant Admin, I want my data to be private, so that other agencies can't see my bookings.

---

**T51 · Keycloak in docker-compose**
- **Story:** As a developer, I want Keycloak running locally with its own database, so that I can test login.
- **Done when:**
  - Keycloak and a Postgres database for it are in docker-compose
  - The realm `bookinghub` has clients `bookinghub-api` and `bookinghub-web`
  - The realm is exported to `infra/keycloak/realm.json` and imported automatically on start

**T52 · JWT authentication in the API**
- **Story:** As the platform, I want every request checked for a valid token, so that only logged-in users can use the API.
- **Done when:**
  - JWT bearer validates the issuer, audience and lifetime
  - The OpenAPI UI can log in with OAuth2 (Authorization Code + PKCE)
  - No token → 401, wrong role → 403

**T53 · Roles and policies**
- **Story:** As a Platform Admin, I want different users to have different permissions, so that agents can't delete hotels.
- **Done when:**
  - Roles: `platform-admin`, `tenant-admin`, `agent`, `guest`
  - Named policies are used on the endpoints (`RequireRole`, or custom requirements)
  - Tests cover each role with a fake token

**T54 · Tenants module: onboard an agency**
- **Story:** As a Platform Admin, I want to create a travel agency (tenant), so that it can start booking.
- **Done when:**
  - A new `Tenants` module with schema `tenants` and a `Tenant` aggregate (Name, Slug, Status, Plan)
  - `POST /tenants` (platform-admin only)
  - `TenantCreated` is published

**T55 · Invite users to a tenant**
- **Story:** As a Tenant Admin, I want to invite my agents by email, so that they can log in to my agency.
- **Done when:**
  - The Keycloak Admin API creates the user, sets the `tenant_id` attribute or Organization, and sends an invite email
  - Membership is stored in `tenants.memberships`
  - The `tenant_id` claim appears in the user's token

**T56 · Tenant resolution**
- **Story:** As the platform, I want to know the current tenant on every request, so that all logic is tenant-aware.
- **Done when:**
  - `ITenantContext` is filled by middleware from the JWT claim
  - Requests without a tenant are rejected (except platform-admin endpoints)
  - The tenant id is added to every log line

**T57 · Data isolation with EF global filters**
- **Story:** As a Tenant Admin, I want to only ever see my own bookings, so that our data stays private.
- **Done when:**
  - `ITenantOwned` entities get `TenantId` automatically on save
  - A global query filter `e => e.TenantId == tenant.Id` applies to them
  - Integration test: tenant A cannot read tenant B's booking by id (404)

**T58 · Postgres row-level security (advanced)**
- **Story:** As a security officer, I want the database itself to block cross-tenant reads, so that one bug can't leak data.
- **Done when:**
  - RLS policies exist on tenant tables, using `current_setting('app.tenant_id')`
  - An EF connection interceptor sets the tenant per connection
  - A raw SQL test proves the isolation

**T59 · Per-tenant settings**
- **Story:** As a Tenant Admin, I want to set my currency and markup %, so that prices fit my business.
- **Done when:**
  - `TenantSettings` holds Currency, MarkupPercent, Language and EnabledProviders
  - `GET` and `PUT /tenant/settings` (tenant-admin)
  - Search prices include the tenant's markup

**T60 · B2B API access and rate limiting**
- **Story:** As a Tenant Admin, I want my own system to call the API with client credentials, so that we can automate bookings.
- **Done when:**
  - A Keycloak service-account client per tenant (client credentials flow)
  - ASP.NET rate limiting per tenant (for example, 100 requests per minute), returning 429
  - Docs on how to get a token → **tag `v6.0`**

---

# V7 – RabbitMQ, Outbox and Integration (Tasks 61–70)

**Level:** Senior
**Goal:** reliable **asynchronous** communication. Events are never lost and never processed twice.

```text
Module → [DB transaction: data + outbox row] → Outbox worker → RabbitMQ
RabbitMQ → Consumer → [Inbox check] → Handler      (+ retry, DLQ)
```

**You learn:** AMQP (exchanges, queues, routing keys), message-bus libraries, outbox and inbox, idempotency, retries, dead-letter queues, correlation IDs, webhooks.

**Epic story:** As the platform, I want module events delivered reliably, so that emails and integrations never miss a booking.

---

**T61 · RabbitMQ basics**
- **Story:** As a developer, I want to understand RabbitMQ by using the raw client first, so that libraries don't feel like magic.
- **Done when:**
  - RabbitMQ (with the management UI) is in docker-compose
  - A small console demo shows direct, fanout and topic exchanges
  - Your notes explain exchange vs queue vs binding vs ack

**T62 · Set up the message bus library**
- **Story:** As a developer, I want a message bus library on RabbitMQ, so that I get retries, serialization and consumers for free.
- **Done when:**
  - Wolverine or MassTransit v8 is configured in the host (ADR written)
  - The in-memory `IEventBus` from V5 is now backed by RabbitMQ
  - A test message is published and consumed

**T63 · Integration event contracts**
- **Story:** As a developer, I want event contracts that are clear and versioned, so that consumers don't break.
- **Done when:**
  - Events like `BookingCreatedV1`, `BookingCancelledV1` and `TenantCreatedV1` are in the `*.Contracts` projects
  - Every event has EventId, OccurredAt, TenantId and CorrelationId
  - Rules for versioning are written down (only add fields; make a new version for breaking changes)

**T64 · Transactional Outbox**
- **Story:** As the platform, I want events saved in the same transaction as the data, so that no event is lost if the app crashes.
- **Done when:**
  - There is an outbox table per module schema
  - A background worker publishes pending messages and marks them sent
  - Test: kill the app after commit → after restart the event is still delivered

**T65 · Inbox and idempotent consumers**
- **Story:** As the platform, I want each event handled only once, so that guests never get 2 emails.
- **Done when:**
  - An inbox table stores processed MessageIds per consumer
  - A duplicate message is skipped
  - Test: publish the same message twice → the handler runs once

**T66 · Notifications module**
- **Story:** As a Guest, I want an email when my booking is confirmed or cancelled, so that I'm always informed.
- **Done when:**
  - A new `Notifications` module consumes the Booking events
  - Email uses Mailpit in docker-compose for local testing, with HTML templates
  - A `notifications.deliveries` log stores the status

**T67 · Retries and the dead-letter queue**
- **Story:** As DevOps, I want failed messages retried and then parked, so that one bad message doesn't block everything.
- **Done when:**
  - Retry policy: 3 immediate retries, then delayed retries (1m, 5m, 15m)
  - After that the message goes to an error or dead-letter queue
  - A small admin endpoint or script can replay messages from the DLQ

**T68 · Correlation ID everywhere**
- **Story:** As DevOps, I want to follow one booking from HTTP through every message, so that I can debug problems.
- **Done when:**
  - An `X-Correlation-Id` header is read or created
  - It is copied into message headers and into the logging scope
  - You can search the logs by one id and see the whole flow

**T69 · Tenant webhooks**
- **Story:** As a Tenant Admin, I want my system notified by webhook when a booking changes, so that I don't need to poll.
- **Done when:**
  - `POST /tenant/webhooks` registers a URL and events
  - Calls are signed with HMAC-SHA256 (`X-Signature` header) and retried with backoff
  - A delivery log exists, with an endpoint to re-send a delivery

**T70 · Messaging integration tests**
- **Story:** As a developer, I want automated tests for the whole event flow, so that messaging bugs are caught in CI.
- **Done when:**
  - Testcontainers RabbitMQ runs in the tests
  - Test: create booking → email recorded → webhook received (fake server, for example WireMock.Net)
  - The tests run in CI → **tag `v7.0`**

---

# V8 – Providers, Redis Offers and Elasticsearch (Tasks 71–80)

**Level:** Senior
**Goal:** real-world search. **Elasticsearch** finds hotels, **providers** give live prices, and **Redis** caches the offers.

```text
Search API → Elasticsearch (content: name, geo, amenities)
           → ProviderGateway → [Simulated | Amadeus later] (live rates)
           → Pricing (tenant markup) → Redis (offers with TTL) → client
```

**You learn:** anti-corruption layer, ports and adapters, parallel fan-out, Polly resilience, cache design, Elasticsearch mappings, analyzers, queries, aggregations, aliases.

**Epic story:** As a Guest, I want fast, smart search with live prices, so that I find the best hotel quickly.

---

**T71 · Providers module: the anti-corruption layer port**
- **Story:** As a developer, I want one canonical provider interface, so that adding Amadeus later doesn't change other modules.
- **Done when:**
  - A `Providers` module has `IHotelProvider` (Search, Reprice, Hold, Confirm, Cancel, GetBooking)
  - Canonical models (`ProviderOffer`, `PricedOffer`) are in `Providers.Contracts`
  - No provider-specific types leak outside the adapter

**T72 · Simulated provider**
- **Story:** As a developer, I want a fake provider with configurable behavior, so that I can test every success and failure path.
- **Done when:**
  - Settings: latency (ms), error rate %, price drift %, "confirm timeout but booking exists"
  - It returns realistic offers for hotels in the Catalog
  - You can register 2 instances with different settings (to act as 2 providers)

**T73 · Provider gateway fan-out**
- **Story:** As a Guest, I want results even if one provider is slow, so that search is always fast.
- **Done when:**
  - Enabled providers are called in parallel, using the tenant settings
  - There is a timeout budget per provider (for example 3s), and partial results are returned
  - Duplicate hotels are merged via a mapping table (`providers.hotel_mappings`)

**T74 · Resilience with Polly**
- **Story:** As the platform, I want broken providers isolated, so that one bad provider doesn't slow everything.
- **Done when:**
  - A resilience pipeline: timeout → circuit breaker → retry (search calls only, never confirm)
  - A `ProviderHealthChanged` event is published when the circuit opens or closes
  - Provider health is shown in `/health/ready`

**T75 · Offer cache in Redis with signed tokens**
- **Story:** As a business owner, I want offers cached with an expiry and protected from tampering, so that no one can book with a fake price.
- **Done when:**
  - Keys: `search:{tenant}:{hash}` (TTL 5 minutes) and `offer:{id}` (TTL 15 minutes)
  - The client gets an HMAC-signed offer token (offerId, tenant, price, expiry)
  - A tampered or expired token is rejected (400 or 410)

**T76 · Elasticsearch basics**
- **Story:** As a developer, I want Elasticsearch and Kibana running locally, so that I can learn search.
- **Done when:**
  - Elasticsearch and Kibana are in docker-compose (security on, with a password)
  - In Kibana Dev Tools you can create an index, index documents, and run `match`, `term` and `bool` queries
  - Your notes explain text vs keyword, analyzers, inverted index and shards/replicas

**T77 · Hotel index and event-based sync**
- **Story:** As a Guest, I want new and updated hotels to appear in search within seconds, so that results are fresh.
- **Done when:**
  - Mapping: name (text + keyword + `search_as_you_type`), city (keyword), location (`geo_point`), stars, amenities (keyword)
  - The Search module consumes `HotelCreated/Updated/Deleted` and indexes them with the `Elastic.Clients.Elasticsearch` client
  - A full-reindex command exists, for the first load

**T78 · Search API on Elasticsearch**
- **Story:** As a Guest, I want to search by text, filters and distance, and see filter counts, so that I find hotels easily.
- **Done when:**
  - Full-text search with typo tolerance (`fuzziness`)
  - Filters for stars and amenities, a geo-distance filter ("within 5 km") and sorting
  - Aggregations return facet counts (stars, amenities), and `GET /search/autocomplete?q=` works

**T79 · Full search flow**
- **Story:** As a Guest, I want one search that gives me matching hotels with live, tenant-priced offers, so that I can book directly.
- **Done when:**
  - Elasticsearch returns candidate hotel ids → provider gateway → pricing markup → cached offers
  - The response has hotel content and the cheapest offer per hotel
  - p95 latency is under 1.5 s with the simulated provider (measure it)

**T80 · Zero-downtime reindex and relevance**
- **Story:** As DevOps, I want to change the index mapping without downtime, so that search never breaks.
- **Done when:**
  - The index is versioned (`hotels_v1`, `hotels_v2`) behind the alias `hotels`
  - Reindex → swap the alias → delete the old index (scripted), using the bulk API
  - A relevance tweak (boost name over description, and stars) is tested with sample queries → **tag `v8.0`**

---

# V9 – Booking Saga, Payments and Observability (Tasks 81–90)

**Level:** Senior
**Goal:** a **bulletproof booking flow** across modules and providers, plus full **observability** and **load testing**.

```text
Saga: Reprice → Hold → AuthorizePayment → Confirm → Capture → Confirmed
      failures → compensations (release hold, void payment)
      unknown result → PendingVerification → reconciliation job
```

**You learn:** orchestration vs choreography, saga state machines, compensation, idempotency keys, reconciliation, OpenTelemetry traces, metrics and logs, k6 load tests.

**Epic story:** As a Guest, I want my booking to either fully succeed or fully fail with my money returned, so that I can trust the platform.

---

**T81 · Payments module**
- **Story:** As a Guest, I want to pay by card, with the money only taken when my room is confirmed, so that I'm never charged for nothing.
- **Done when:**
  - A `Payments` module (schema `payments`) with a `PaymentIntent` aggregate: Authorize, Capture, Void, Refund
  - A fake payment gateway with test cards (success, declined, timeout)
  - All operations are idempotent (by PaymentIntentId)

**T82 · Saga design**
- **Story:** As an architect, I want the booking saga designed on paper first, so that every failure case is handled.
- **Done when:**
  - `docs/architecture/booking-saga.md` has the state diagram, events, timeouts and compensations
  - It includes a table: step → failure → compensation
  - An ADR on orchestration vs choreography

**T83 · Saga orchestrator with persisted state**
- **Story:** As the platform, I want the saga state saved in the database, so that a restart never loses a booking in progress.
- **Done when:**
  - A saga or state machine with Wolverine or MassTransit, stored in `booking.saga_state`
  - Concurrency control on the saga state
  - Test: restart the app in the middle of the saga → it continues

**T84 · Reprice step**
- **Story:** As a Guest, I want to be told if the price changed before I pay, so that I can accept or cancel.
- **Done when:**
  - The saga starts with `Reprice` through the provider
  - If the difference is above the tolerance (for example 1%), the saga goes to `PriceChanged` and the client sees the new price
  - `POST /bookings/{id}/accept-price` continues the saga

**T85 · Happy path: Hold → Pay → Confirm → Capture**
- **Story:** As a Guest, I want to get a confirmation number after I pay, so that my hotel is guaranteed.
- **Done when:**
  - All steps work with the simulated provider and the fake gateway
  - The booking stores the provider confirmation number
  - `BookingConfirmed` is published → email and webhook

**T86 · Compensations**
- **Story:** As a Guest, I want my money released if the hotel can't confirm, so that I'm never charged wrongly.
- **Done when:**
  - Payment declined → release the provider hold → `Failed`
  - Provider rejects the confirm → void the payment → `Failed`
  - Each compensation has a test using the simulated provider settings

**T87 · Unknown outcome and reconciliation**
- **Story:** As a business owner, I want bookings with an unknown provider result checked automatically, so that we never have ghost bookings.
- **Done when:**
  - A confirm timeout → `PendingVerification` (no blind retry)
  - A Quartz.NET job calls `GetBooking(clientRef)` every minute
  - Found → capture → confirmed. Not found → void → failed. Still unknown after 30 minutes → alert

**T88 · Idempotency-Key on bookings**
- **Story:** As a Guest, I want double-clicking "Book" to create only one booking, so that I'm not charged twice.
- **Done when:**
  - The `Idempotency-Key` header is required on `POST /bookings`
  - The response is stored in Redis for 24h, and the same key returns the same response
  - The same key with a different body returns 422

**T89 · OpenTelemetry observability**
- **Story:** As DevOps, I want traces, metrics and logs in one place, so that I can see exactly where a booking failed.
- **Done when:**
  - OpenTelemetry covers ASP.NET Core, HttpClient, EF Core, Npgsql, Redis and the message bus
  - Traces continue across RabbitMQ (trace context in headers)
  - The .NET Aspire dashboard, or Grafana + Tempo + Prometheus + Loki, is in compose, with custom metrics: bookings_created, saga_failed, provider_latency

**T90 · Load testing with k6**
- **Story:** As a tech lead, I want to know how much traffic we can handle, so that we plan before users arrive.
- **Done when:**
  - k6 scripts: search (100 virtual users), and a booking flow (10 virtual users)
  - Results recorded: requests per second, p95, error %, plus the top 3 bottlenecks with a fix for each
  - SLOs written down (for example, search p95 under 1.5 s and booking success rate of at least 99%) → **tag `v9.0`**

---

# V10 – Microservices, Gateway, CI/CD and Kubernetes (Tasks 91–100)

**Level:** Senior → Lead
**Goal:** extract the right modules into **microservices** (only where it makes sense), add an **API gateway**, and build **full CI/CD** to Kubernetes.

```text
Client → YARP Gateway → [Core Monolith: Tenants, Catalog, Booking, Payments, Providers]
                      → [Search Service + Elasticsearch]
                      → [Notifications Service]
          all ↔ RabbitMQ      auth: Keycloak      deploy: GitHub Actions → K8s
```

**You learn:** the strangler fig pattern, service extraction, an API gateway, service-to-service auth, contract testing, container registries, CI/CD pipelines, Kubernetes, Helm, production readiness.

**Epic story:** As the business, I want Search to scale on its own during peak season, so that heavy search traffic doesn't slow down bookings.

---

**T91 · Extraction decision**
- **Story:** As an architect, I want clear reasons for each extraction, so that we don't build microservices just for fun.
- **Done when:**
  - `docs/adr/` has an ADR "Extract Search and Notifications" covering load, scaling needs, team size and data coupling
  - Modules that stay in the monolith are listed, with reasons
  - A strangler fig plan shows the steps

**T92 · Extract the Search service**
- **Story:** As DevOps, I want Search as its own service, so that I can run 5 Search instances and 1 core instance.
- **Done when:**
  - `services/Search` is its own host, Dockerfile and data (Elasticsearch, Redis)
  - It talks to the core only through events and HTTP contracts (no shared DB)
  - The old Search module is removed from the monolith, and all tests are moved and passing

**T93 · Extract the Notifications service**
- **Story:** As DevOps, I want emails and webhooks to run separately, so that sending problems never affect bookings.
- **Done when:**
  - `services/Notifications` has its own DB schema or database
  - It only consumes events from RabbitMQ
  - The monolith works even if Notifications is down (the messages wait in the queue)

**T94 · YARP API gateway**
- **Story:** As an API user, I want one URL for everything, so that I don't care where the services run.
- **Done when:**
  - A `gateway` project with YARP routes `/search/**` → Search and everything else → Core
  - The gateway validates the JWT, applies rate limits, and adds the correlation id
  - CORS and HTTPS are handled at the gateway

**T95 · Service-to-service communication and security**
- **Story:** As a security officer, I want internal calls authenticated too, so that a compromised container can't call everything.
- **Done when:**
  - Typed HttpClients (or gRPC for one call, as a learning exercise) with resilience
  - Services use Keycloak client credentials tokens with audience checks
  - Service discovery uses Aspire or Kubernetes DNS names (no hard-coded IPs)

**T96 · Contract testing**
- **Story:** As a developer, I want CI to fail if I break an event or API another service uses, so that deployments are safe.
- **Done when:**
  - Pact (or JSON-schema snapshot tests with Verify) covers 2 events and 1 HTTP API
  - Consumer and provider tests run in CI
  - An event-versioning test: an old consumer still reads the new event

**T97 · Docker images and registry**
- **Story:** As DevOps, I want a versioned image for each service, so that I can deploy or roll back any version.
- **Done when:**
  - Images are built for core, search, notifications and gateway
  - Tags: `sha` and semantic version, pushed to GitHub Container Registry
  - A Trivy scan fails the build on critical vulnerabilities

**T98 · Full CI/CD pipeline**
- **Story:** As a developer, I want merge to main to deploy to staging automatically and to production after approval, so that releases are fast and safe.
- **Done when:**
  - Stages: build → unit tests → architecture tests → integration tests → contract tests → images → deploy staging → smoke tests → manual approval → prod
  - Only changed services are built (path filters or a matrix)
  - GitHub Environments hold the secrets, and a rollback job exists

**T99 · Kubernetes deployment**
- **Story:** As DevOps, I want everything running on Kubernetes with auto-scaling, so that the system handles peak traffic.
- **Done when:**
  - A local cluster with kind or minikube; Helm charts (or Aspire-generated manifests) for each service
  - Liveness and readiness probes, ConfigMaps and Secrets, resource limits
  - The Search HPA scales from 1 to 5 pods during the k6 test (show the evidence)

**T100 · Production readiness and portfolio**
- **Story:** As a senior developer, I want the project production-ready and well documented, so that it shows my skills to employers.
- **Done when:**
  - Chaos tests (stop RabbitMQ, stop Elasticsearch, slow provider) → the system degrades gracefully, with the results written down
  - A runbook covers alerts, common failures, backups and restore of Postgres and the Keycloak realm
  - A final README has the architecture diagrams, the journey V1→V10, what you learned, and a demo video → **tag `v10.0`** 🎉

---

## Appendix A – Topic → where you learn it

| Topic | Tasks |
|---|---|
| REST / EF Core / PostgreSQL | T01–T10 |
| Clean Architecture | T11–T14 |
| Testing (unit, integration, Testcontainers) | T15, T16, T49, T70, T96 |
| Docker / docker-compose | T02, T17, T18, T97 |
| CI/CD (GitHub Actions) | T19, T47, T49, T97, T98 |
| DDD | T21–T30, T41, T50 |
| Mediator / CQRS | T31–T40 |
| Redis | T40, T75, T88 |
| Modular Monolith | T41–T50 |
| Keycloak / Security | T51–T55, T60, T95 |
| Multi-tenancy | T54–T60 |
| RabbitMQ / Outbox / Inbox | T61–T70 |
| Integration (providers, webhooks) | T69, T71–T75 |
| Elasticsearch | T76–T80 |
| Saga / Payments | T81–T88 |
| Observability / performance | T20, T36, T68, T89, T90 |
| Microservices / Gateway / Kubernetes | T91–T100 |

## Appendix B – Final folder structure (after V10)

```text
BookingHub/
├─ src/
│  ├─ Host/                 (core monolith host)
│  ├─ BuildingBlocks/
│  └─ Modules/  Tenants | Catalog | Booking | Payments | Providers | Pricing
├─ services/  Search | Notifications | Gateway
├─ tests/     ArchitectureTests | <Module>.UnitTests | IntegrationTests | ContractTests | k6/
├─ infra/     docker-compose.yml | keycloak/realm.json | helm/ | k8s/
├─ docs/      adr/ | architecture/ | ddd/ | learning-notes.md | runbook.md
└─ .github/workflows/  ci.yml | cd.yml
```
