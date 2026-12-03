# ADR-0006: Keeping `RoomInventory` Inside the Booking Module

- **Status:** Accepted
- **Date:** 2026-12-04
- **Version:** V5 (Task T44)

## Context

In V3 (T30), we introduced the `RoomInventory` aggregate per `(RoomTypeId, Date)` guarded by PostgreSQL's `xmin` optimistic concurrency token so 20 parallel bookings for the last room produce exactly 1 success (`201`) and 19 conflicts (`409`). During the V5 split into a Modular Monolith, we had to decide whether `RoomInventory` should remain inside the **Booking** module or be extracted into a fifth standalone **Inventory** module.

## Decision

Keep **`RoomInventory` inside the `Booking` module** (`booking.room_inventories`, managed by `BookingDbContext`).

## Rationale

1. **Single-Transaction Atomicity:** Reserving nightly inventory (`CreateBooking`) and releasing it (`CancelBooking`) must succeed or roll back atomically with inserting/updating the `Booking` aggregate. Keeping both aggregates in `BookingDbContext` guarantees ACID consistency in a single PostgreSQL transaction without introducing distributed two-phase commits or premature sagas.
2. **Optimistic Concurrency Simplicity:** Under heavy contention on the last room, PostgreSQL `xmin` conflict detection rolls back both the booking row and the inventory update together cleanly.
3. **Right-Sized Boundaries for V5:** In V8–V9, external suppliers (`Providers` module) and the `BookingSaga` will orchestrate remote holds and compensations across modules; splitting local inventory before external provider holds exist would add cross-module coordination cost with zero business benefit.

## Consequences

- **Positive:** Atomic booking + inventory transactions, zero overbooking under concurrency, and fewer moving parts in V5.
- **Positive:** `Search` stays completely decoupled by consuming `BookingCreatedIntegrationEvent` and `BookingCancelledIntegrationEvent` to maintain its own `search.room_availabilities` projection.
- **Trade-off:** If a future requirement introduces an independent inventory-allocation channel (e.g., B2B allotment blocks managed separately from reservations), `RoomInventory` can later be extracted behind an `IInventoryApi` contract.
