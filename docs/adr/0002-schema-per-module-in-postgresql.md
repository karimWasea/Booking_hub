# ADR-0002: Schema-per-Module Isolation in PostgreSQL

- **Status:** Accepted
- **Date:** 2026-12-04
- **Version:** V5 (Task T45)

## Context

Sharing a single `public` PostgreSQL schema and a single `AppDbContext` allowed cross-context foreign keys (`bookings.RoomTypeId → room_types.Id`, `hotel_stats.HotelId → hotels.Id`) and SQL joins across bounded contexts. While convenient in V1–V4, shared schemas make independent module evolution and future database extraction difficult.

## Decision

Keep a single PostgreSQL server/database for operational simplicity during V5–V9, while isolating every module into its **own PostgreSQL schema, `DbContext`, and `__EFMigrationsHistory` table**:

| Module | `DbContext` | Default Schema | Migrations History Table |
|---|---|---|---|
| Catalog | `CatalogDbContext` | `catalog` | `catalog.__EFMigrationsHistory` |
| Booking | `BookingDbContext` | `booking` | `booking.__EFMigrationsHistory` |
| Search | `SearchDbContext` | `search` | `search.__EFMigrationsHistory` |
| Notifications | `NotificationsDbContext` | `notifications` | `notifications.__EFMigrationsHistory` |

Cross-schema foreign keys and cross-schema SQL joins are forbidden. Referential checks that previously relied on cross-context FKs (such as blocking hotel deletion when bookings exist) now go through public module contracts (`IBookingApi.HasBookingsForHotelAsync`), and read models (`search.*`) stay synchronized via integration events.

## Consequences

- **Positive:** Each module owns its schema and migrations lifecycle independently; migrating a module to a dedicated PostgreSQL instance in V10 requires only changing its connection string.
- **Positive:** `IModuleMigrationRunner` orchestrates all module migrations cleanly at startup and in Testcontainers fixtures.
- **Trade-off:** No database-level FK across schemas; historical snapshots (such as `HotelName` and `RoomTypeName` on `booking.bookings`) are intentionally denormalized at booking time.
