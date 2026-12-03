# ADR-0004: In-Process Integration Event Bus (`IEventBus`)

- **Status:** Accepted
- **Date:** 2026-12-04
- **Version:** V5 (Task T46)

## Context

When `Catalog` creates/updates/deletes a hotel or changes a room price, `Search` must update its read models. When `Booking` creates or cancels a reservation, `Search` must update availability and `hotel_stats`, and `Notifications` must send guest emails and persist delivery audit logs. Calling `Search` and `Notifications` synchronously from `Catalog` and `Booking` would tightly couple core write paths to downstream read/notification concerns.

## Decision

Introduce a thin **`IEventBus`** and **`IIntegrationEventHandler<TIntegrationEvent>`** abstraction in `BuildingBlocks.Application`, backed by **`InMemoryEventBus`** in `BuildingBlocks.Infrastructure` for V5:
- **Domain Events** (`IDomainEvent`) remain private to the owning module and are mapped via module-specific `IDomainEventMapper`s after `UnitOfWork` commits.
- **Integration Events** (`IIntegrationEvent`) are immutable `sealed record`s published in `*.Contracts` assemblies and dispatched via `IEventBus.PublishAsync(...)` post-commit.
- Handlers run within the current process in V5, giving deterministic testability while establishing the exact seam needed to swap `InMemoryEventBus` for **Transactional Outbox + RabbitMQ (Wolverine / MassTransit v8) + Inbox** in V7.

## Consequences

- **Positive:** Loose coupling across `Catalog`, `Booking`, `Search`, and `Notifications`; zero broker operational overhead in V5–V6; drop-in upgrade path for RabbitMQ in V7.
- **Trade-off:** In-process delivery does not survive a process crash between DB commit and consumer execution — explicitly addressed by the Transactional Outbox in V7 (T64).
