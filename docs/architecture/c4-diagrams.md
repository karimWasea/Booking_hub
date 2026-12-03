# BookingHub V5 — C4 Architecture Diagrams (T50)

This document presents the **C4 Model** views (Level 1: System Context, Level 2: Container, Level 3: Component) for **BookingHub V5 (Modular Monolith)**.

---

## Level 1 — System Context Diagram

```mermaid
flowchart TB
    Guest["👤 Guest / Traveler\nSearches available hotels,\ncreates & cancels bookings"]
    Admin["👤 Platform Admin\nManages hotels, room types,\nand nightly pricing"]

    BookingHub["🏨 BookingHub Platform\nHotel discovery, booking management,\ninventory control & guest notifications"]

    Email["📧 Email Delivery\n(LoggingEmailSender in V5;\nMailpit/SMTP in V7)"]

    Guest -->|"Browse, search, book & cancel (HTTPS)"| BookingHub
    Admin -->|"Manage hotels & rates (HTTPS)"| BookingHub
    BookingHub -->|"Booking confirmation & cancellation emails"| Email
```

---

## Level 2 — Container Diagram

```mermaid
flowchart TB
    Browser["🌐 Web Browser / API Client\n(Angular 22 SPA or HTTP client)"]

    subgraph ContainerBoundary["BookingHub Deployment (Docker / Railway)"]
        WebHost["🚀 BookingHub.Api (ASP.NET Core .NET 10)\nModular Monolith Host serving Minimal APIs,\nScalar OpenAPI UI & bundled Angular 22 SPA"]
    end

    subgraph DataStores["Infrastructure Containers"]
        Postgres[("🐘 PostgreSQL 17\n4 isolated schemas:\ncatalog · booking · search · notifications")]
        Redis[("⚡ Redis 7\nL2 Distributed Cache for HybridCache")]
    end

    Browser -->|"HTTPS / JSON (/api/*, /hotels/*, /bookings/*)"| WebHost
    WebHost -->|"EF Core + Npgsql\n(1 DbContext per module schema)"| Postgres
    WebHost -->|"HybridCache L1 + L2\n(StackExchange.Redis)"| Redis
```

---

## Level 3 — Component Diagram (Inside `BookingHub.Api` Modular Monolith)

```mermaid
flowchart TB
    Host["BookingHub.Api Host\nProgram.cs · Serilog · HealthChecks · Mediator Pipeline\n(Logging → Validation → Caching → Transaction)"]

    subgraph CatalogMod["Catalog Module (5 Projects)"]
        CatApi["Catalog.Api\nHotels & RoomTypes Minimal APIs"]
        CatApp["Catalog.Application\nCommands, Queries, ICatalogApi"]
        CatDom["Catalog.Domain\nHotel, RoomType, Address, Money"]
        CatInf["Catalog.Infrastructure\nCatalogDbContext (schema: catalog)"]
        CatCon["Catalog.Contracts\nICatalogApi, Hotel* / RoomType* Events"]
    end

    subgraph BookingMod["Booking Module (5 Projects)"]
        BookApi["Booking.Api\nBookings Minimal APIs"]
        BookApp["Booking.Application\nCreate/Cancel/Complete, IBookingApi"]
        BookDom["Booking.Domain\nBooking, RoomInventory (xmin), Policies"]
        BookInf["Booking.Infrastructure\nBookingDbContext (schema: booking)"]
        BookCon["Booking.Contracts\nIBookingApi, Booking* Events"]
    end

    subgraph SearchMod["Search Module (5 Projects)"]
        SrchApi["Search.Api\nGET /hotels/search"]
        SrchApp["Search.Application\nSearchHotelsQuery, Event Consumers, ISearchApi"]
        SrchDom["Search.Domain\nHotelListing, RoomAvailability, HotelStats"]
        SrchInf["Search.Infrastructure\nSearchDbContext (schema: search)"]
        SrchCon["Search.Contracts\nSearch DTOs, ISearchApi"]
    end

    subgraph NotifMod["Notifications Module (5 Projects)"]
        NotifApp["Notifications.Application\nBooking Event Consumers, INotificationsApi"]
        NotifDom["Notifications.Domain\nNotificationDelivery"]
        NotifInf["Notifications.Infrastructure\nNotificationsDbContext (schema: notifications)"]
        NotifCon["Notifications.Contracts\nINotificationsApi"]
    end

    Bus[["IEventBus (InMemoryEventBus)\nBuildingBlocks.Infrastructure"]]
    Blocks["BuildingBlocks Shared Kernel\nDomain · Application · Infrastructure · Web"]

    Host --> CatApi
    Host --> BookApi
    Host --> SrchApi
    Host --> NotifApp

    CatApi --> CatApp --> CatDom
    CatApp --> CatInf
    CatApp --> CatCon
    CatApp -->|"Sync delete guard"| BookCon

    BookApi --> BookApp --> BookDom
    BookApp --> BookInf
    BookApp --> BookCon
    BookApp -->|"Sync room lookup & price"| CatCon

    SrchApi --> SrchApp --> SrchDom
    SrchApp --> SrchInf
    SrchApp --> SrchCon

    NotifApp --> NotifDom
    NotifApp --> NotifInf
    NotifApp --> NotifCon

    CatApp -.->|"Hotel* / RoomType* Events"| Bus
    BookApp -.->|"Booking* Events"| Bus
    Bus -.->|"Consume"| SrchApp
    Bus -.->|"Consume"| NotifApp

    CatInf --> Blocks
    BookInf --> Blocks
    SrchInf --> Blocks
    NotifInf --> Blocks
```
