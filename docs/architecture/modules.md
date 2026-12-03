# BookingHub V5 — Modular Monolith Design Document (T41)

This document defines the module boundaries, ownership, data schemas, contracts, and communication rules for **BookingHub V5 (Modular Monolith)**. Every architectural rule described here is physically enforced by `.csproj` references and automatically verified in CI by `BookingHub.ArchitectureTests` (T47).

---

## 1. Architectural Principles

1. **Single Deployable Host, Strict Internal Boundaries:** All four V5 modules run inside one ASP.NET Core host (`BookingHub.Api`) while remaining isolated as independent vertical subsystems.
2. **Physical 5-Project Module Layout (Option B):** Each module is split into five projects so layer and module boundaries are enforced at compile time:
   - `BookingHub.Modules.<Name>.Domain` — Aggregates, entities, value objects, domain policies, domain events (**zero NuGet dependencies**).
   - `BookingHub.Modules.<Name>.Application` — Vertical-slice commands, queries, validators, module contract implementations, and event handlers.
   - `BookingHub.Modules.<Name>.Infrastructure` — Dedicated EF Core `DbContext` with its own PostgreSQL schema, migrations history table, repositories, and persistence adapters.
   - `BookingHub.Modules.<Name>.Contracts` — Public DTOs, synchronous module API interfaces (`I<Name>Api`), and immutable `IIntegrationEvent` records.
   - `BookingHub.Modules.<Name>.Api` — Minimal API endpoints (`IEndpoint`) and `Add<Name>Module()` DI composition entry point.
3. **Contract-Only Cross-Module References:** A module may **never** reference another module's `Domain`, `Application`, `Infrastructure`, or `Api` assemblies. Only `*.Contracts` references are permitted.
4. **Database Schema Isolation:** Each module owns its own PostgreSQL schema and `__EFMigrationsHistory` table (`catalog`, `booking`, `search`, `notifications`). Cross-schema foreign keys and cross-schema SQL joins are strictly forbidden.
5. **Thin Technical Shared Kernel (`BuildingBlocks`):** `BuildingBlocks.Domain`, `BuildingBlocks.Application`, `BuildingBlocks.Infrastructure`, and `BuildingBlocks.Web` contain **only** generic technical infrastructure (never business rules or domain entities).

---

## 2. V5 Module Catalog

| Module | Classification | PostgreSQL Schema | Owned Tables | Primary Responsibility |
|---|---|---|---|---|
| **Catalog** | Core | `catalog` | `hotels`, `room_types` | System of record for hotels, addresses, star ratings, room types, capacities, and base nightly rates. |
| **Booking** | Core | `booking` | `bookings`, `room_inventories` | Booking lifecycle state machine (`Pending → Confirmed → Cancelled / Completed`), weekend pricing & cancellation policies, and per-date `RoomInventory` optimistic concurrency (`xmin`). |
| **Search** | Supporting | `search` | `hotel_listings`, `room_type_listings`, `room_availabilities`, `hotel_stats` | Fast, denormalized read-only hotel search (city, stay dates, guest capacity, live availability, pagination) and aggregated hotel booking statistics without cross-schema joins. |
| **Notifications** | Generic | `notifications` | `deliveries` | Pure asynchronous event consumer dispatching guest confirmation/cancellation emails and persisting delivery audit records. |

### Future Modules (Roadmap V6–V9)

| Module | Target Version | Schema | Scope |
|---|---|---|---|
| **Tenants & Access** | V6 | `tenants` | Keycloak JWT auth, travel agency onboarding, memberships, tenant settings, EF global filters, Postgres RLS. |
| **Providers** | V8 | `providers` | Anti-corruption layer (`IHotelProvider`), simulated & external suppliers (Amadeus), Polly resilience, fan-out gateway. |
| **Payments** | V9 | `payments` | Idempotent `PaymentIntent` (`Authorize → Capture / Void / Refund`) orchestrated by the Booking Saga. |

---

## 3. Detailed Module Specifications

### 3.1 Catalog Module (`catalog`)

- **Aggregates & Value Objects:** `Hotel` (root), `RoomType` (child entity), `HotelId`, `RoomTypeId`, `Address`, `Money`.
- **Commands (Write Side):**
  - `CreateHotelCommand` → `POST /hotels`
  - `UpdateHotelCommand` → `PUT /hotels/{id}`
  - `DeleteHotelCommand` → `DELETE /hotels/{id}` (guards via `IBookingApi.HasBookingsForHotelAsync`)
  - `AddRoomTypeCommand` → `POST /hotels/{id}/room-types`
  - `ChangeRoomTypePriceCommand` → `PATCH /hotels/{id}/room-types/{roomTypeId}/price`
- **Queries (Read Side):**
  - `GetAllHotelsQuery` → `GET /hotels`
  - `GetHotelByIdQuery` (`ICacheableQuery`, HybridCache L1 + Redis L2) → `GET /hotels/{id}`
  - `GetRoomTypesQuery` → `GET /hotels/{id}/room-types`
- **Public Contract (`Catalog.Contracts`):**
  - `ICatalogApi`:
    - `GetRoomTypeAsync(Guid roomTypeId)` — returns room type pricing, capacity, count, and parent hotel summary.
    - `GetHotelSummaryAsync(Guid hotelId)` — returns hotel summary metadata.
    - `GetAllHotelSnapshotsAsync()` — returns hotel/room-type snapshots for initial Search read-model synchronization on startup seeding.
- **Published Integration Events:**
  - `HotelCreatedIntegrationEvent`
  - `HotelUpdatedIntegrationEvent`
  - `HotelDeletedIntegrationEvent`
  - `RoomTypeAddedIntegrationEvent`
  - `RoomTypePriceChangedIntegrationEvent`
- **Consumed Integration Events:** None.
- **Allowed Cross-Module Contract Dependency:** `Booking.Contracts` (`IBookingApi` for delete guard).

### 3.2 Booking Module (`booking`)

- **Aggregates & Policies:** `Booking` (root, stores point-in-time snapshot of `HotelId`, `HotelName`, `HotelCity`, `RoomTypeId`, `RoomTypeName`), `RoomInventory` (root, per `(RoomTypeId, Date)` with PostgreSQL `xmin` concurrency), `DateRange`, `Email`, `Money`, `WeekendPricingPolicy`, `StandardCancellationPolicy`.
  - *Decision:* `RoomInventory` stays inside `Booking` rather than a separate `Inventory` module so booking creation/cancellation and inventory reservation/release commit atomically in a single `BookingDbContext` transaction (see [ADR-0006](../adr/0006-room-inventory-inside-booking-module.md)).
- **Commands (Write Side):**
  - `CreateBookingCommand` → `POST /bookings` (calls `ICatalogApi.GetRoomTypeAsync`, reserves per-night `RoomInventory`, confirms booking atomically)
  - `CancelBookingCommand` → `POST /bookings/{id}/cancel` (evaluates `ICancellationPolicy`, releases `RoomInventory`)
  - `CompleteBookingCommand` → `POST /bookings/{id}/complete`
- **Queries (Read Side):**
  - `GetBookingByIdQuery` → `GET /bookings/{id}` (reads exclusively from `booking.bookings` — zero joins to `catalog`)
- **Public Contract (`Booking.Contracts`):**
  - `IBookingApi`:
    - `HasBookingsForHotelAsync(Guid hotelId)` — checks `booking.bookings` without exposing internals.
- **Published Integration Events:**
  - `BookingCreatedIntegrationEvent` (carries full booking summary: `BookingId`, `HotelId`, `HotelName`, `HotelCity`, `RoomTypeId`, `RoomTypeName`, `GuestName`, `GuestEmail`, `CheckIn`, `CheckOut`, `TotalPrice`, `Currency`)
  - `BookingConfirmedIntegrationEvent`
  - `BookingCancelledIntegrationEvent`
  - `BookingCompletedIntegrationEvent`
- **Consumed Integration Events:** None.
- **Allowed Cross-Module Contract Dependency:** `Catalog.Contracts` (`ICatalogApi`).

### 3.3 Search Module (`search`)

- **Read Models & Domain Helpers:** `HotelListing`, `RoomTypeListing`, `RoomAvailabilityProjection`, `HotelStats`, `StayPriceCalculator`.
- **Commands:** None (pure projection/read module updated via integration events).
- **Queries (Read Side):**
  - `SearchHotelsQuery` → `GET /hotels/search` (reads exclusively from `search.*` tables using `AsNoTracking()` and MVCC `RepeatableRead` snapshots for date-range queries).
- **Public Contract (`Search.Contracts`):**
  - `ISearchApi`: `GetHotelStatsAsync(Guid hotelId)`, `SyncCatalogSnapshotsAsync(...)`.
  - Search request/response DTOs (`SearchHotelsRequest`, `HotelSearchItemResponse`, `AvailableRoomTypeResponse`, `PagedResponse<T>`, `HotelStatsDto`).
- **Published Integration Events:** None in V5 (`OfferSelected` in V8).
- **Consumed Integration Events:**
  - From `Catalog.Contracts`: `HotelCreatedIntegrationEvent`, `HotelUpdatedIntegrationEvent`, `HotelDeletedIntegrationEvent`, `RoomTypeAddedIntegrationEvent`, `RoomTypePriceChangedIntegrationEvent`.
  - From `Booking.Contracts`: `BookingCreatedIntegrationEvent` (increments `search.room_availabilities` and `search.hotel_stats`), `BookingCancelledIntegrationEvent` (decrements `search.room_availabilities`).
- **Allowed Cross-Module Contract Dependencies:** `Catalog.Contracts`, `Booking.Contracts`.

### 3.4 Notifications Module (`notifications`)

- **Domain Entities:** `NotificationDelivery` (immutable audit record of every outbound notification: `Id`, `BookingId`, `RecipientEmail`, `NotificationType`, `Subject`, `Body`, `Status`, `SentAtUtc`).
- **Commands / Queries:** Event-driven outbound pipeline; exposes `INotificationsApi.GetDeliveriesForBookingAsync(Guid bookingId)`.
- **Public Contract (`Notifications.Contracts`):** `INotificationsApi`, `NotificationDeliveryDto`.
- **Published Integration Events:** None (terminal consumer).
- **Consumed Integration Events:**
  - From `Booking.Contracts`: `BookingCreatedIntegrationEvent` (dispatches booking confirmation email & logs delivery), `BookingCancelledIntegrationEvent` (dispatches cancellation email & logs delivery).
- **Allowed Cross-Module Contract Dependency:** `Booking.Contracts`.

---

## 4. Context Map & Interaction Matrix

```mermaid
flowchart TB
    Host["BookingHub.Api (Host + Angular SPA)"]

    subgraph Monolith["Modular Monolith Process"]
        Catalog["Catalog Module\nschema: catalog"]
        Booking["Booking Module\nschema: booking"]
        Search["Search Module\nschema: search"]
        Notifications["Notifications Module\nschema: notifications"]
        Bus[["In-Process IEventBus\n(Swappable for RabbitMQ in V7)"]]
        Blocks["BuildingBlocks\nDomain · Application · Infrastructure · Web"]
    end

    Host --> Catalog
    Host --> Booking
    Host --> Search
    Host --> Notifications

    Booking -->|"Sync OHS/PL: ICatalogApi"| Catalog
    Catalog -->|"Sync OHS/PL: IBookingApi (delete guard)"| Booking

    Catalog -.->|"Async PL: Hotel* / RoomType* Events"| Bus
    Booking -.->|"Async PL: Booking* Events"| Bus
    Bus -.->|"Consume: sync listings, availability, stats"| Search
    Bus -.->|"Consume: send emails + delivery log"| Notifications

    Catalog --> Blocks
    Booking --> Blocks
    Search --> Blocks
    Notifications --> Blocks
```

### Communication Rules

| Pattern | When to Use | V5 Mechanism | Future V7–V10 Evolution |
|---|---|---|---|
| **Synchronous Contract** | Immediate answer needed during a command (`Booking → ICatalogApi`, `Catalog → IBookingApi`) | In-process interface in `*.Contracts` | HTTP/gRPC client behind the same interface if extracted |
| **Domain Event** | Side effect strictly inside the owning module | Mediator `INotification` dispatched post-commit by module `UnitOfWork` | Unchanged (always in-process within module) |
| **Integration Event** | Cross-module state propagation (`Catalog → Search`, `Booking → Search & Notifications`) | `IEventBus` (`InMemoryEventBus`) publishing `*.Contracts` events post-commit | Swapped for Transactional Outbox + RabbitMQ (Wolverine/MassTransit) in V7 |
| **Direct Internal Reference / Cross-Schema Join** | **Never** | Blocked by `.csproj` graph & `BookingHub.ArchitectureTests` | Remains forbidden |
