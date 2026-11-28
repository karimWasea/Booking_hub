# BookingHub — Event Storming & Bounded Contexts

This document captures the **Domain Event Storming** board for BookingHub V3 (Tactical DDD) and establishes the **first draft of Bounded Contexts** and their **Context Map**, bridging the current Clean Architecture codebase toward the V5 Modular Monolith and V6–V10 distributed target architecture.

---

## 1. Actors

| Actor | Scope | Responsibilities & Goals |
|---|---|---|
| **Platform Admin** | V1–V10 | Creates, updates, renames, and deletes hotels; adds room types and adjusts nightly prices; onboards travel agency tenants *(V6+)* and manages platform health/DLQ replays *(V7+)*. |
| **Guest** | V1–V10 | Searches available hotels and room types, creates bookings, views reservation details, cancels bookings within policy, and accepts/rejects repriced offers *(V9+)*. |
| **Tenant Admin / Agent** *(Future, V6+)* | V6–V10 | **Tenant Admin** manages agency settings (currency, markup %, enabled providers), invites agents via Keycloak, configures B2B webhooks, and manages API credentials. **Agent** searches and books hotels on behalf of travelers within their tenant boundary. |
| **System / Clock** | V3–V10 | Drives time-based and automated policies: marks past `Confirmed` stays as `Completed` after check-out, expires cached offers and provider holds *(V8–V9)*, dispatches Outbox messages *(V7+)*, and runs the `PendingVerification` reconciliation job *(V9+)*. |

---

## 2. Event Storming Board (Commands → Aggregates → Events → Policies & Read Models)

### 2.1 Core V3 Flows (Tactical DDD)

| Flow | Actor | Command | Aggregate | Domain Event(s) | Downstream Policies & Side Effects | Read Models Updated |
|---|---|---|---|---|---|---|
| **Create Hotel** | Platform Admin | `CreateHotel` | `Hotel` | `HotelCreated` | Sync catalog content to Search index *(V5/V8)*; invalidate hotel list cache *(V4)*. | `HotelSummary`, `SearchHotelIndex` *(V5+)* |
| **Update / Rename Hotel** | Platform Admin | `RenameHotel` / `UpdateHotelDetails` | `Hotel` | `HotelUpdated` *(optional V3/V5)* | Evict cached hotel details in Redis *(V4)*; re-index hotel document *(V8)*. | `HotelDetails`, `SearchHotelIndex` |
| **Delete Hotel** | Platform Admin | `DeleteHotel` | `Hotel` | `HotelDeleted` *(guarded: fails if bookings exist)* | Remove hotel from Search index *(V8)*; evict caches. | `HotelSummary`, `SearchHotelIndex` |
| **Add Room Type** | Platform Admin | `AddRoomType` | `Hotel` | `RoomTypeAdded` | Initialize/seed `RoomInventory` allocation capacity for upcoming dates; refresh search availability projections. | `HotelRoomTypes`, `SearchAvailability` |
| **Change Room Price** | Platform Admin / Tenant Admin *(V6+)* | `ChangeRoomTypePrice` | `Hotel` | `RoomTypePriceChanged` | Evict hotel/search caches *(V4)*; future bookings use new base rate (existing bookings remain unaffected). | `HotelRoomTypes`, `SearchHotelIndex` |
| **Create Booking** | Guest / Agent *(V6+)* | `CreateBooking` | `RoomInventory` + `Booking` | `InventoryReserved`, `BookingCreated` | Reserve 1 room per night in `[CheckIn, CheckOut)` with `xmin` optimistic concurrency; compute `TotalPrice` via `IPricingPolicy`; in V3 immediately confirm (no payment step yet); log audit & increment hotel stats *(V4)*; send confirmation email *(V4/V7)*. | `BookingDetails`, `HotelStats` *(V4)*, `RoomAvailabilityView` |
| **Confirm Booking** | System (V3) / Booking Saga *(V9)* | `ConfirmBooking` | `Booking` | `BookingConfirmed` | Dispatch confirmation email & tenant webhook *(V7)*; invalidate search availability cache *(V4/V8)*. | `BookingDetails`, `NotificationDeliveryLog` *(V7)* |
| **Cancel Booking** | Guest / Agent *(V6+)* | `CancelBooking` | `Booking` + `RoomInventory` | `BookingCancelled`, `InventoryReleased` | Evaluate `ICancellationPolicy` (free `>= 48h`, 1-night fee `< 48h`, reject at/after check-in); release reserved room count for every stay night; trigger refund/void *(V9)*; send cancellation email & webhook *(V7)*. | `BookingDetails`, `RoomAvailabilityView`, `HotelStats` |
| **Complete Stay** | System / Clock | `CompleteBooking` | `Booking` | `BookingCompleted` | Transition `Confirmed → Completed` once check-out date passes; finalize stay metrics/analytics. | `BookingDetails`, `HotelStats` |

> **Concurrency note (V3 T30):** `RoomInventory` is intentionally a separate aggregate per `(RoomTypeId, Date)` rather than living inside `Hotel`. Reserving or releasing inventory uses PostgreSQL `xmin` optimistic concurrency; conflicting writes for the last room fail with `409 Conflict` rather than overbooking.

### 2.2 Upcoming Context Flows (V6–V9 Evolution)

| Bounded Context | Actor / Trigger | Command | Aggregate / State | Event(s) | Downstream Policies |
|---|---|---|---|---|---|
| **Identity & Tenants** *(V6)* | Platform Admin / Tenant Admin | `OnboardTenant`, `InviteUser`, `UpdateTenantSettings` | `Tenant`, `Membership`, `TenantSettings` | `TenantCreated`, `ProviderCredentialsChanged` | Provision Keycloak user/claims (`tenant_id`, roles); notify `Providers` of credential changes; invalidate tenant search cache. |
| **Search & Providers** *(V8)* | Guest / Agent | `SearchHotels` (Query) | `HotelContent` (ES) + `ProviderGateway` (ACL) | `OfferSelected`, `ProviderHealthChanged` | Query ES for candidate hotels → parallel fan-out to enabled providers (Polly circuit breaker) → apply `Pricing` markup → cache signed `OfferToken` in Redis. |
| **Booking Saga & Payments** *(V9)* | Guest / Agent / Clock | `StartBookingSaga`, `AcceptRepricedOffer`, `ReconcilePendingBooking` | `BookingSagaState`, `PaymentIntent`, `Booking` | `OfferRepriced`, `ProviderHoldAcquired`, `PaymentAuthorized`, `PaymentCaptured`, `PaymentVoided`, `BookingConfirmed`, `BookingFailed` | Orchestrate `Reprice → Hold → Authorize → Confirm → Capture`; compensate (`ReleaseHold`, `VoidPayment`) on decline/rejection; route confirm timeouts to `PendingVerification` + Quartz reconciliation job. |
| **Notifications** *(V7)* | Integration Events (RabbitMQ) | `SendBookingEmail`, `DeliverTenantWebhook` | `NotificationDelivery`, `WebhookSubscription` | *(terminal consumer)* | Deduplicate via Inbox; render HTML email (Mailpit/SMTP); sign webhooks with HMAC-SHA256; retry with backoff (`1m`, `5m`, `15m`) → DLQ. |

---

## 3. Event Storming Timeline (Mermaid)

Color legend follows standard Event Storming notation:
- **Yellow** = Actor · **Blue** = Command · **Pale Yellow** = Aggregate · **Orange** = Domain Event · **Lilac** = Policy / Reaction · **Green** = Read Model

```mermaid
flowchart LR
    classDef actor fill:#FFF3B0,stroke:#B7950B,color:#1A1A1A
    classDef command fill:#AED6F1,stroke:#2471A3,color:#1A1A1A
    classDef aggregate fill:#FCF3CF,stroke:#D4AC0D,color:#1A1A1A
    classDef event fill:#FAD7A0,stroke:#CA6F1E,color:#1A1A1A
    classDef policy fill:#D7BDE2,stroke:#7D3C98,color:#1A1A1A
    classDef readmodel fill:#A9DFBF,stroke:#1E8449,color:#1A1A1A

    subgraph CatalogFlow["1. Catalog Management (V3)"]
        direction LR
        A_Admin["Platform Admin"]:::actor
        C_CreateHotel["CreateHotel"]:::command
        C_AddRoom["AddRoomType"]:::command
        C_ChangePrice["ChangeRoomTypePrice"]:::command
        AG_Hotel["Hotel Aggregate"]:::aggregate
        E_HotelCreated["HotelCreated"]:::event
        E_RoomAdded["RoomTypeAdded"]:::event
        E_PriceChanged["RoomTypePriceChanged"]:::event
        RM_Search["Search Hotel Index and Cache"]:::readmodel
        P_InitInv["Policy: Seed RoomInventory"]:::policy

        A_Admin --> C_CreateHotel --> AG_Hotel --> E_HotelCreated --> RM_Search
        A_Admin --> C_AddRoom --> AG_Hotel --> E_RoomAdded --> P_InitInv
        E_RoomAdded --> RM_Search
        A_Admin --> C_ChangePrice --> AG_Hotel --> E_PriceChanged --> RM_Search
    end

    subgraph BookingFlow["2. Booking, Inventory and Stay Lifecycle (V3)"]
        direction LR
        A_Guest["Guest or Agent"]:::actor
        A_Clock["System Clock"]:::actor
        C_CreateBooking["CreateBooking"]:::command
        C_ConfirmBooking["ConfirmBooking"]:::command
        C_CancelBooking["CancelBooking"]:::command
        C_CompleteBooking["CompleteBooking"]:::command
        AG_Inventory["RoomInventory Aggregate"]:::aggregate
        AG_Booking["Booking Aggregate"]:::aggregate
        E_InvReserved["InventoryReserved"]:::event
        E_BookingCreated["BookingCreated"]:::event
        E_BookingConfirmed["BookingConfirmed"]:::event
        E_BookingCancelled["BookingCancelled"]:::event
        E_InvReleased["InventoryReleased"]:::event
        E_BookingCompleted["BookingCompleted"]:::event
        P_AutoConfirm["Policy: Confirm or Start Saga (V9)"]:::policy
        P_ReleaseInv["Policy: Release RoomInventory"]:::policy
        P_Notify["Policy: Send Email and Webhook"]:::policy
        RM_Booking["Booking Details and HotelStats"]:::readmodel

        A_Guest --> C_CreateBooking
        C_CreateBooking --> AG_Inventory --> E_InvReserved
        C_CreateBooking --> AG_Booking --> E_BookingCreated
        E_BookingCreated --> P_AutoConfirm --> C_ConfirmBooking --> AG_Booking --> E_BookingConfirmed
        E_BookingCreated --> RM_Booking
        E_BookingConfirmed --> P_Notify
        E_BookingConfirmed --> RM_Booking

        A_Guest --> C_CancelBooking --> AG_Booking --> E_BookingCancelled
        E_BookingCancelled --> P_ReleaseInv --> AG_Inventory --> E_InvReleased
        E_BookingCancelled --> P_Notify
        E_BookingCancelled --> RM_Booking

        A_Clock --> C_CompleteBooking --> AG_Booking --> E_BookingCompleted --> RM_Booking
    end

    subgraph FutureFlow["3. Future Distributed Flows (V6-V9)"]
        direction LR
        A_TenantAdmin["Tenant Admin (V6)"]:::actor
        C_Onboard["OnboardTenant and Settings"]:::command
        AG_Tenant["Tenant Aggregate"]:::aggregate
        E_TenantCreated["TenantCreated"]:::event
        P_Saga["Booking Saga Orchestrator (V9)"]:::policy
        AG_Payment["PaymentIntent Aggregate (V9)"]:::aggregate
        E_PaymentDone["PaymentAuthorized and Captured"]:::event

        A_TenantAdmin --> C_Onboard --> AG_Tenant --> E_TenantCreated
        P_Saga --> AG_Payment --> E_PaymentDone
    end
```

---

## 4. Bounded Contexts (First Draft)

In **V3**, all contexts begin as cleanly separated namespaces inside `BookingHub.Domain` / `Application` / `Infrastructure`. In **V5**, each becomes an isolated module with its own PostgreSQL schema, `DbContext`, and `*.Contracts` project. In **V10**, `Search` and `Notifications` are extracted into standalone microservices while the transactional core remains in the modular monolith.

### 4.1 Core Bounded Contexts (V3 → V5)

| Bounded Context | Primary Responsibility | Owned Data & Aggregates | Schema *(V5+)* | Key Public Interactions |
|---|---|---|---|---|
| **Catalog** | Source of truth for hotels, room types, capacities, addresses, star ratings, and base nightly rates. | `Hotel` (root), `RoomType`, `Address`, `Money` | `catalog` | Exposes sync `ICatalogApi` (`GetRoomTypePrice`, `GetHotelSummary`); publishes `HotelCreated`, `HotelUpdated`, `HotelDeleted`, `RoomTypeAdded`, `RoomTypePriceChanged`. |
| **Booking** | Enforces booking lifecycle state machine (`Pending → Confirmed → Cancelled / Completed`), pricing/cancellation policies, room availability ledger, and later the orchestrated Booking Saga. | `Booking` (root), `RoomInventory` (root, per date), `DateRange`, `Email`, `IPricingPolicy`, `ICancellationPolicy`; *(V9)* `BookingItem`, `BookingSagaState` | `booking` | Calls `Catalog.Contracts` (and later `Providers.Contracts`, `Payments.Contracts`) synchronously; publishes `BookingCreated`, `BookingConfirmed`, `BookingCancelled`, `BookingCompleted`, `BookingFailed`. |
| **Search** | Fast read-optimized discovery: full-text search, geo-distance filtering, facets, autocomplete, availability filtering, and signed Redis offer caching. | `HotelContent` read model, Elasticsearch `hotels` index *(V8)*, Redis search & offer cache *(V4/V8)* | `search` | Consumes Catalog events (`Hotel*`, `RoomType*`), `BookingConfirmed`/`Cancelled`, and `MarkupRulesChanged`; calls `Providers` + `Pricing` synchronously in V8; publishes `OfferSelected` *(analytics)*. |
| **Identity** *(evolves into **Identity & Tenants** in V6)* | Authentication, authorization (JWT, roles: `platform-admin`, `tenant-admin`, `agent`, `guest`), travel agency onboarding, memberships, per-tenant isolation, and encrypted provider credentials. | Keycloak realm `bookinghub` *(V6)*; `Tenant` (root), `Membership`, `TenantSettings`, `ApiClient`, `ProviderCredential` | `tenants` *(+ Keycloak DB)* | Provides `ITenantContext` and authorization policies to every module; publishes `TenantCreated`, `ProviderCredentialsChanged`. |
| **Notifications** | Reliable outbound customer and B2B communications: transactional emails (confirmation, cancellation) and HMAC-signed tenant webhooks with delivery audit logs. | `NotificationTemplate`, `NotificationDelivery`, `WebhookSubscription`, Inbox table *(V7)* | `notifications` | Pure downstream event consumer (`BookingCreated`, `BookingConfirmed`, `BookingCancelled`, `Payment*`); never called synchronously by Booking. |

### 4.2 Planned Extension Contexts (V8–V9)

| Bounded Context | Introduced | Primary Responsibility | Owned Data & Schema |
|---|---|---|---|
| **Pricing** | V6 / V8 | Commercial markup rules, agency commissions, and FX conversion applied on top of net rates. | `MarkupRule`, `Commission`, `FxRate` (`pricing`) |
| **Providers** | V8 | Anti-Corruption Layer (`IHotelProvider`) & resilient fan-out gateway (`ProviderGateway`) isolating external suppliers (`SimulatedProvider`, `AmadeusProvider`). | `ProviderCallLog`, `HotelMapping` (`providers`) |
| **Payments** | V9 | Idempotent two-phase card payment processing (`Authorize → Capture / Void / Refund`) decoupled from supplier logic. | `PaymentIntent`, `Transaction` (`payments`) |

---

## 5. Context Map

Standard DDD Context Map patterns used below:
- **U / D** = Upstream / Downstream
- **OHS / PL** = Open Host Service / Published Language (`*.Contracts` interfaces and versioned integration events)
- **ACL** = Anti-Corruption Layer (translates external or upstream models into local domain terms)
- **CF** = Conformist (downstream adopts upstream's published contract directly)

```mermaid
flowchart TB
    classDef core fill:#D6EAF8,stroke:#2471A3,color:#1A1A1A
    classDef supporting fill:#D5F5E3,stroke:#1E8449,color:#1A1A1A
    classDef generic fill:#FCF3CF,stroke:#B7950B,color:#1A1A1A
    classDef external fill:#FADBD8,stroke:#C0392B,color:#1A1A1A

    Identity["Identity and Tenants (V6) — Auth, JWT, Tenant Isolation"]:::generic
    Catalog["Catalog (Core) — Hotel and RoomType"]:::core
    Booking["Booking (Core) — Booking, RoomInventory, Saga"]:::core
    Search["Search (Supporting) — Content, ES Index, Offers"]:::supporting
    Notifications["Notifications (Generic) — Email and Webhooks"]:::generic

    Pricing["Pricing (V8) — Markup, Commission, FX"]:::supporting
    Providers["Providers (V8) — ACL and Fan-Out Gateway"]:::supporting
    Payments["Payments (V9) — PaymentIntent"]:::generic
    ExtSuppliers["External Hotel Suppliers — Simulated or Amadeus"]:::external

    Identity -->|"U (OHS) to D (CF): JWT and ITenantContext"| Catalog
    Identity -->|"U (OHS) to D (CF): JWT and ITenantContext"| Booking
    Identity -->|"U (OHS) to D (CF): TenantSettings"| Search
    Identity -->|"U (PL) to D: ProviderCredentialsChanged"| Providers

    Catalog -->|"U (OHS/PL) to D: ICatalogApi (sync)"| Booking
    Catalog -->|"U (PL) to D: Hotel and RoomType events (async)"| Search

    Booking -->|"U (PL) to D: Booking events (async)"| Notifications
    Booking -->|"U (PL) to D: BookingConfirmed and Cancelled (async)"| Search

    Search -.->|"D to U (V8 sync): Live rates"| Providers
    Search -.->|"D to U (V8 sync): Apply markup"| Pricing
    Booking -.->|"D to U (V9 sync): Reprice, Hold, Confirm"| Providers
    Booking -.->|"D to U (V9 sync): Authorize, Capture, Void"| Payments
    Payments -.->|"U (PL) to D (V9 async): Payment events"| Notifications

    Providers -.->|"D (ACL) from U: Supplier APIs"| ExtSuppliers
```

> **Cross-cutting BuildingBlocks (V5 T48):** Technical primitives (`Entity`, `AggregateRoot`, `IDomainEvent`, `Result`, `Error`, CQRS behaviors, Outbox/Inbox infrastructure) live in a thin **Shared Kernel** (`BuildingBlocks.*`) containing **zero** business rules.

---

## 6. Event Storming Hotspots & Open Decisions

Hotspots captured during modeling to guide upcoming tasks (T22–T30 and V5–V9):

1. **`Booking` confirmation timing (V3 vs V9):** In V3, there is no payment gateway yet, so `CreateBooking` creates a `Pending` booking and immediately transitions it to `Confirmed` (preserving the full state machine `Pending → Confirmed → Cancelled / Completed` for T25 while keeping the seam ready for V9's `BookingSaga`).
2. **`RoomInventory` ownership (V3 T30 vs V5 T44):** `RoomInventory` starts inside the `Booking` context because reservation and cancellation must atomically coordinate booking state and nightly room counts. In V5 T44, we will record an ADR on whether `RoomInventory` stays inside `Booking` or splits into a dedicated `Inventory` module.
3. **Sync contracts vs async events:** Queries/commands requiring an immediate answer (`Booking → Catalog`, `Search → Providers`, `Booking → Payments`) use in-process `*.Contracts` interfaces; state-change notifications (`Catalog → Search`, `Booking → Notifications`) use domain events in V3/V4 and Transactional Outbox + RabbitMQ integration events from V7 onward.
4. **Hotel deletion vs Booking reference integrity:** Deleting a `Hotel` in `Catalog` must remain blocked if bookings exist (`Conflict`). Once `Catalog` and `Booking` split into separate schemas in V5, this check transitions from a SQL join/FK check to a contract call (`IBookingApi.HasBookingsForHotelAsync`) or soft-deactivation (`DeactivateHotel`).
5. **Confirm timeout unknown outcome (V9):** Never blindly retry a timed-out supplier `Confirm` call; transition the saga to `PendingVerification` and let the reconciliation job query `GetBookingAsync(BookingItemId)` before deciding to `Capture` or `Void`.
