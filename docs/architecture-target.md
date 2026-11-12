# Booking Platform – Enhanced Architecture (v2)

## 1. What's wrong or missing in the current design

| # | Problem in current diagram | Why it matters | Fix |
|---|---|---|---|
| 1 | RabbitMQ is used for everything, and module → module calls are left unclear | Search → Providers needs a **synchronous** answer. Sending it through a broker adds latency and makes things harder for no gain | Use **in-process contracts** for queries and commands. Use **RabbitMQ only for integration events** |
| 2 | Dual write (DB commit + publish to RabbitMQ) | If the process crashes between the two, you lose events or create phantom bookings | **Transactional Outbox** for writes and an **Inbox** (idempotent consumers) for reads, per module |
| 3 | No **Payments** module | A booking saga without a payment step is only half a saga | Add a Payments module (authorize → capture / void) |
| 4 | No **Pricing / Markup** | B2B tenants always want their own margins, commissions and currency | Add a Pricing module (or a sub-domain of Tenants), applied to search results |
| 5 | Search mixes static and live data | Hotel names, images and geo data rarely change. Rates and availability change every minute | Split into a **Content** store (Postgres, synced daily) and **Availability** (live from providers, cached in Redis) |
| 6 | Offer cache with no re-validation step | Cached prices go stale, and booking at a stale price loses money | Offers get a **TTL and a signed offer token**. The saga starts with a **re-price** step |
| 7 | No handling for the "unknown outcome" of a provider call | A provider timeout during *confirm* is the #1 real-world booking bug: you can't tell whether the booking exists | Add a `PendingVerification` saga state plus a **reconciliation job** |
| 8 | Booking is hotel-only | "Flights later" would mean a rewrite | Generic `Booking` → `BookingItem` (ProductType = Hotel / Flight / …) from day one |
| 9 | Multi-tenancy isn't specified | Risk of data leaking between tenants | Tenant comes from a JWT claim, plus an EF global query filter, plus optional Postgres **RLS** |
| 10 | No cross-cutting concerns | You can't debug a distributed saga without traces | OpenTelemetry, correlation IDs carried through messages, Idempotency-Key, rate limiting |

## 2. Enhanced architecture

```mermaid
flowchart TD
    Client["Client / Web / B2B API"] --> GW["Gateway layer - YARP in host v1<br/>Rate limit, Idempotency-Key, CorrelationId"]
    GW -->|"JWT validated against Keycloak"| Host

    subgraph Host["MODULAR MONOLITH - ASP.NET Core Host"]
        direction TB
        TA["Tenants and Access<br/>tenants, users, API keys,<br/>provider credentials"]
        PR["Pricing<br/>markup, commission, FX"]
        SE["Search<br/>Content + Availability"]
        BK["Booking<br/>saga orchestrator"]
        PAY["Payments<br/>authorize, capture, void"]
        PV["Providers<br/>ACL + adapters"]
        NO["Notifications<br/>email, webhook"]
        BUS[["In-process contracts<br/>queries and commands"]]
        OB[["Outbox / Inbox per module"]]
    end

    SE -->|"sync"| BUS
    BK -->|"sync"| BUS
    BUS --> PV
    BUS --> PR
    BUS --> PAY

    OB <--> MQ[("RabbitMQ<br/>integration events")]
    MQ --> NO
    MQ --> SE

    Host --> PG[("PostgreSQL<br/>schema per module")]
    SE --> RD[("Redis<br/>offer cache, locks,<br/>idempotency keys")]
    GW --> KC["Keycloak - own DB"]

    PV --> SIM["Simulated provider<br/>latency and fault injection"]
    PV -.later.-> AMA["Amadeus Hotels"]
    PV -.later.-> FL["Flights providers"]

    Host --> OTEL["OpenTelemetry → Aspire Dashboard / Grafana"]
```

### Communication rules

| Interaction | Mechanism | Example |
|---|---|---|
| Query or command between modules that needs an answer | In-process interface in `Module.Contracts` (with MediatR or Wolverine) | `Search → IProviderGateway.SearchAsync()` |
| Something happened and others may care | Integration event over the Outbox → RabbitMQ | `BookingConfirmed` → Notifications, Search (invalidate cache) |
| Inside a module | Domain events, in-process | `BookingItemConfirmed` |
| ❌ Forbidden | Reading another module's schema or tables, or referencing another module's internals | enforced by architecture tests |

## 3. Module breakdown

| Module | Schema | Owns | Publishes | Consumes |
|---|---|---|---|---|
| **Tenants & Access** | `tenants` | Tenant, Membership, ApiClient, ProviderCredential (encrypted), TenantSettings | `TenantCreated`, `ProviderCredentialsChanged` | – |
| **Pricing** | `pricing` | MarkupRule, Commission, FxRate | `MarkupRulesChanged` | – |
| **Search** | `search` | HotelContent (static), search sessions; Redis offers | `OfferSelected` (analytics) | `BookingConfirmed`, `MarkupRulesChanged` → invalidate |
| **Booking** | `booking` | Booking, BookingItem, **BookingSagaState**, Traveler | `BookingConfirmed`, `BookingFailed`, `BookingCancelled` | `PaymentAuthorized/Failed` (or sync) |
| **Payments** | `payments` | PaymentIntent, Transaction | `PaymentAuthorized`, `PaymentCaptured`, `PaymentVoided` | – |
| **Providers** | `providers` | Provider call log (audit), static mapping (hotel IDs ↔ provider codes) | `ProviderHealthChanged` | `ProviderCredentialsChanged` |
| **Notifications** | `notifications` | Templates, delivery log, webhook subscriptions | – | `Booking*`, `Payment*` |

## 4. Booking saga (the core of the system)

```mermaid
stateDiagram-v2
    [*] --> Repricing
    Repricing --> PriceChanged: price differs above tolerance
    PriceChanged --> [*]: client must accept the new price
    Repricing --> Holding: price OK
    Holding --> AuthorizingPayment: provider pre-book OK
    Holding --> Failed: no availability
    AuthorizingPayment --> Confirming: payment authorized
    AuthorizingPayment --> ReleasingHold: payment declined
    ReleasingHold --> Failed
    Confirming --> Capturing: provider confirmed
    Confirming --> PendingVerification: timeout, outcome unknown
    Confirming --> VoidingPayment: provider rejected
    PendingVerification --> Capturing: reconciliation finds booking
    PendingVerification --> VoidingPayment: reconciliation finds none
    VoidingPayment --> Failed
    Capturing --> Confirmed
    Confirmed --> [*]
    Failed --> [*]
```

Key rules:
- **Orchestration, not choreography.** The Booking module owns the state machine, and its state is persisted in `booking.saga_state`.
- Every provider call carries a **client reference** (`BookingItemId`) so reconciliation can look the booking up later.
- **Retry only idempotent operations.** Never blindly retry `Confirm`; send it to `PendingVerification` instead.
- The saga has a **timeout**, because provider holds expire (often after 10–20 min).

## 5. Providers module: Anti-Corruption Layer

```text
IHotelProvider (port, in Providers.Contracts – canonical model only)
 ├─ SearchAsync(SearchCriteria)        → ProviderOffer[]
 ├─ RepriceAsync(OfferToken)           → PricedOffer
 ├─ HoldAsync / ConfirmAsync / CancelAsync
 └─ GetBookingAsync(clientRef)         → used by reconciliation

ProviderGateway (fan-out)
 ├─ resolves enabled providers + credentials per tenant
 ├─ parallel calls with a per-provider timeout budget (e.g. 3s); returns partial results
 ├─ Polly v8 pipeline: timeout → circuit breaker → retry (search only)
 └─ normalizes + dedupes hotels via the static mapping table

Adapters: SimulatedProvider (v1) | AmadeusProvider (later) | Flight adapters (later, IFlightProvider)
```

> [!TIP]
> Build the **Simulated provider** to be configurable: latency, error rate, price drift, "confirm timeout but booking actually exists". That makes it your test harness for every saga path in section 4.

## 6. Caching strategy (Redis)

| Key | Content | TTL |
|---|---|---|
| `search:{tenant}:{hash(criteria)}` | List of offer IDs + summary | 2–5 min |
| `offer:{offerId}` | Full offer + provider payload needed to book | 15 min |
| `idem:{tenant}:{Idempotency-Key}` | Stored response of POST /bookings | 24 h |
| `lock:booking:{offerId}` | Stops double-booking of the same offer | 30 s |

The offer token returned to the client is **HMAC-signed** (offerId, tenant, price, expiry), so clients can't tamper with prices.

## 7. Multi-tenancy & security

- Keycloak realm per environment, with **Organizations** (KC 25+) or a `tenant_id` claim mapper.
- `ITenantContext` is resolved from the JWT (or API key for B2B), used by an EF Core global query filter on every tenant-owned entity, plus optional Postgres RLS as defense in depth.
- Provider credentials are encrypted at rest (ASP.NET Data Protection, or a Vault / Key Vault later).
- Policies: `tenant-admin`, `agent`, `api-client`, `platform-admin`.

## 8. Solution structure (.NET)

```text
src/
  Host/                         Booking.Host (API, composition root, YARP later)
  AppHost/                      .NET Aspire – runs Postgres, Redis, RabbitMQ, Keycloak locally
  BuildingBlocks/
    BuildingBlocks.Domain        Entity, AggregateRoot, DomainEvent, Result
    BuildingBlocks.Application   CQRS abstractions, behaviors (validation, logging, tx)
    BuildingBlocks.Infrastructure Outbox/Inbox, EF base, tenant filter, messaging
  Modules/
    Tenants/   Tenants.Domain | Tenants.Application | Tenants.Infrastructure | Tenants.Contracts | Tenants.Api
    Search/    ...
    Booking/   ...
    Payments/  ...
    Pricing/   ...
    Providers/ ... + Providers.Simulated
    Notifications/ ...
tests/
  ArchitectureTests             module isolation rules (NetArchTest / ArchUnitNET)
  <Module>.UnitTests
  IntegrationTests              Testcontainers (Postgres, Redis, RabbitMQ)
```

Rule: other modules may only reference `X.Contracts`. Each module has its own `DbContext` and schema, and registers itself via `services.AddBookingModule(config)`.

## 9. Technology choices

| Concern | Choice | Note |
|---|---|---|
| Messaging + Outbox + Sagas | **MassTransit** or **Wolverine** | ⚠️ MassTransit v9+ is commercial; v8 stays OSS. Wolverine is free and has a built-in outbox and sagas. **Decide this early.** |
| ORM | EF Core + Npgsql | Schema per module, migrations per module |
| Resilience | Polly v8 (`Microsoft.Extensions.Resilience`) | |
| Background jobs | Quartz.NET (reconciliation, content sync) | Or Wolverine scheduled messages |
| Local orchestration | .NET Aspire | Free dashboard and OTel |
| Observability | OpenTelemetry + Serilog | Trace context carried in message headers |
| Testing | xUnit, Testcontainers, Verify | |

## 10. Phased roadmap

| Phase | Scope |
|---|---|
| **v0 – Skeleton** | Aspire AppHost, Host, BuildingBlocks, Keycloak auth, Tenants module, architecture tests |
| **v1 – Search** | Providers ACL + Simulated provider, Search (content + availability), Redis cache, Pricing markup |
| **v1.1 – Book** | Booking saga, Payments (fake gateway), Outbox/Inbox, Notifications (email), reconciliation job |
| **v2 – Real provider** | Amadeus adapter, hotel mapping, provider health and circuit breakers |
| **v3 – Scale-out** | YARP as a separate gateway; extract Search (highest load) into its own service. This is easy because it already talks only through contracts and events |
| **v4 – Flights** | `IFlightProvider`, flight search vertical, multi-item bookings (hotel + flight in one saga) |
