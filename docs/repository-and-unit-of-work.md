# Repositories and Unit of Work on top of EF Core

EF Core already implements the repository and unit-of-work patterns:

- `DbSet<T>` is a repository for `T`.
- `DbContext` tracks changes and `SaveChangesAsync` commits them as one unit of work.
- `IDbContextTransaction` gives explicit transaction boundaries.

Adding another layer is a **design choice**, not a rule. This project uses repositories
because it makes the dependency rule visible and keeps the Application layer free of EF Core.

## When a repository on top of EF Core is useful

- **You need to isolate the domain/application from the ORM.** Application services depend on
  `IHotelRepository`, not on `DbContext` or `IQueryable`.
- **The query is more than CRUD.** Hotel search filters by city, dates, guest capacity and live
  availability across bookings. Keeping that query behind an intent-revealing method
  (`SearchAsync`) prevents EF/LINQ details from leaking into controllers or services.
- **You want to swap or fake the data source.** Unit tests can use an in-memory fake; integration
  tests use the real PostgreSQL implementation.
- **You want to enforce aggregate boundaries.** Repositories expose only operations that make sense
  for the aggregate (for example, `GetRoomTypeForUpdateAsync` owns the `FOR UPDATE` locking detail).
- **You want one place for persistence-specific concerns.** Migrations, SQL locking hints and
  provider-specific behaviour stay in Infrastructure.

## When it is not useful

- **It is a thin wrapper around `DbSet`.** `GetAll`, `GetById`, `Add`, `Remove` that only forward
  calls add ceremony without reducing coupling.
- **It leaks `IQueryable`.** Returning `IQueryable<T>` lets callers compose queries and defeats the
  abstraction. Prefer explicit methods or read models.
- **It hides `SaveChanges` semantics.** A repository that calls `SaveChanges` internally makes it
  hard to combine several changes in one transaction. Keep `SaveChangesAsync` on `IUnitOfWork`.
- **It becomes a generic repository for every entity.** Generic repositories tend to expose
  operations that are invalid for some aggregates and encourage an anemic domain model.
- **You are only doing simple CRUD and never expect to test or swap the provider.** Using
  `DbContext` directly can be simpler and perfectly reasonable.

## What this project does

```text
Application
  IHotelRepository
  IBookingRepository
  IUnitOfWork / IUnitOfWorkTransaction
        ^
        | implemented by
Infrastructure
  HotelRepository
  BookingRepository
  UnitOfWork
  AppDbContext + migrations
```

- The interfaces live in `BookingHub.Application/Abstractions/Persistence`.
- The EF Core implementations live in `BookingHub.Infrastructure/Data`.
- `UnitOfWork` owns `SaveChangesAsync` and explicit transactions.
- `BookingService` opens a transaction, asks `IBookingRepository` to lock the room type row,
  checks availability, inserts the booking, saves and commits.
- `HotelService` owns the business rules; `HotelRepository` owns the search query and read models.

The trade-off is a small amount of indirection and mapping code. It is worth it here because the
project is a learning codebase that is deliberately exercising Clean Architecture, and because the
search and locking queries are non-trivial. For a small CRUD service, using `DbContext` directly
would be a defensible choice.
