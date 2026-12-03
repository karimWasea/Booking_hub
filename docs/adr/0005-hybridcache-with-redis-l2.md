# ADR-0005: HybridCache with Redis L2 Distributed Backing

- **Status:** Accepted
- **Date:** 2026-12-04
- **Version:** V4–V5 (Tasks T40, T48)

## Context

Hotel detail lookups (`GET /hotels/{id}`) are read-heavy and change infrequently. Caching purely in memory (`IMemoryCache`) causes divergence across replicas, while raw `IDistributedCache` requires manual JSON serialization, risks cache stampedes under high concurrency, and adds network latency on every read.

## Decision

Standardize caching in `BuildingBlocks.Application` + `BuildingBlocks.Infrastructure` on **`Microsoft.Extensions.Caching.Hybrid` (`HybridCache`)** backed by **Redis (`StackExchangeRedis`)** when `ConnectionStrings:Redis` or `REDIS_URL` is configured:
- Queries opt in declaratively via `ICacheableQuery` (`CacheKey`, `Expiration`, `Tags`).
- `CachingBehavior<TRequest, TResponse>` runs before `TransactionBehavior`, caches **only** unwrapped successful payloads (`L1 = 1 min`, `L2 = 5 min`), never caches failures (`404`/`409`), and provides built-in stampede protection.
- Module-prefixed keys (e.g. `catalog:hotels:{id}`) prevent key collisions across modules, and write handlers call `ICacheInvalidator.RemoveAsync(...)` after persistence commits.

## Consequences

- **Positive:** Sub-millisecond L1 hits with cross-instance L2 coherence via Redis, graceful degradation to L1-only when Redis is unset, and clean reuse across all modules.
- **Trade-off:** Eventual consistency window across L1 instances if another instance mutates a key without pub/sub backplane invalidation (acceptable for short 1-minute L1 TTL; Redis-backed offer tokens in V8 use L2 TTLs directly).
