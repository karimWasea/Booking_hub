# ADR-0001: Modular Monolith with 5-Project Module Layout

- **Status:** Accepted
- **Date:** 2026-12-04
- **Version:** V5 (Tasks T41–T50)

## Context

In V1–V4, BookingHub evolved from a single API project into a 4-layer Clean Architecture with DDD aggregates, vertical slices, and CQRS. However, all features still lived inside one `AppDbContext`, one `BookingHub.Domain` assembly, and one `BookingHub.Application` assembly. Any handler could directly query or join tables belonging to another bounded context, creating hidden coupling that would make extracting services in V10 expensive.

## Decision

Adopt a **Modular Monolith** architecture inside a single deployable ASP.NET Core host (`BookingHub.Api`) with **four isolated modules** in V5 (`Catalog`, `Booking`, `Search`, `Notifications`) and a thin technical shared kernel (`BuildingBlocks`).

Each module uses a **strict 5-project layout (Option B)**:
- `*.Domain` (zero NuGet dependencies)
- `*.Application`
- `*.Infrastructure`
- `*.Contracts` (public DTOs, sync interfaces, `IIntegrationEvent` records)
- `*.Api` (Minimal API endpoints + `Add<Module>Module()` DI composition)

Cross-module references are permitted **exclusively** against `*.Contracts` assemblies and are enforced automatically in CI by `BookingHub.ArchitectureTests` (`NetArchTest.Rules`).

## Consequences

- **Positive:** Compile-time enforcement of both Clean Architecture layers and Bounded Context boundaries; single deployment artifact and zero distributed-network overhead until scale demands extraction in V10.
- **Positive:** Extracting `Search` or `Notifications` into standalone microservices later requires replacing only transport adapters (`IEventBus` → RabbitMQ in V7, `ICatalogApi` → HTTP/gRPC in V10).
- **Trade-off:** Higher project count in `BookingHub.sln` (25 `src` projects + 12 `tests` projects) and explicit contract DTO mapping instead of sharing domain entities across features.
