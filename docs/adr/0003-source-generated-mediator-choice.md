# ADR-0003: Source-Generated Mediator Over MediatR v13+

- **Status:** Accepted
- **Date:** 2026-12-04
- **Version:** V4–V5 (Tasks T32, T42)

## Context

BookingHub uses the mediator pattern to decouple Minimal API endpoints from CQRS command/query handlers and to run uniform cross-cutting pipeline behaviors (`LoggingBehavior`, `ValidationBehavior`, `CachingBehavior`, `TransactionBehavior`). Starting with v13, MediatR moved to a commercial license; meanwhile, a hand-rolled reflection mediator (`MiniMediator`, built in T31 for learning) incurs runtime reflection, heap `Task` allocations, and lacks Native AOT compatibility.

## Decision

Use the MIT-licensed **`Mediator.Abstractions` + `Mediator.SourceGenerator` (`3.0.2`)** library:
- `BuildingBlocks.Application` and module `*.Application` projects reference only `Mediator.Abstractions`.
- Only the composition root (`BookingHub.Api`) references `Mediator.SourceGenerator` and registers all four module `*.Application` assemblies in `AddMediator(...)`.
- `TransactionBehavior<TRequest, TResponse>` uses `IModuleCommand.ModuleName` + `IUnitOfWorkResolver` (keyed DI) to wrap each module's write commands in that module's own `DbContext` transaction.

## Consequences

- **Positive:** Zero licensing cost, compile-time handler wiring, `ValueTask<T>` return types with minimal allocations, and compile-time errors for missing handlers.
- **Positive:** Clean multi-module support without running the source generator in every module project.
- **Trade-off:** All module Application assemblies must be explicitly listed in `BookingHub.Api/Program.cs` when adding a new module.
