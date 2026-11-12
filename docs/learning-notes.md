# Learning Notes

## V1 – Simple CRUD API (Tasks T01–T10)

### What I Learned
- **ASP.NET Core + .NET 10 OpenAPI & Scalar:** `Microsoft.AspNetCore.OpenApi` + `Scalar.AspNetCore` gives a clean interactive UI (`/scalar/v1`) without Swashbuckle boilerplate.
- **EF Core + PostgreSQL Migrations:** Modeling entities with Fluent API constraints (`CK_hotels_stars`, `CK_bookings_dates`, unique index `(HotelId, Name)`, `HasPrecision(18, 2)`, string enum conversion) keeps database invariants intact alongside application validation.
- **DTO Separation:** Keeping request/response DTOs separate from EF Core entities avoids over-posting, prevents circular serialization issues, and keeps OpenAPI schemas explicit.
- **Availability & Half-Open Intervals `[CheckIn, CheckOut)`:** Modeling hotel stays as half-open date intervals (`b.CheckIn < checkOut && b.CheckOut > checkIn`) lets one guest check out on the same day another checks in, and checking peak per-night occupancy across overlapping stays avoids false conflicts when two non-overlapping bookings fall inside a longer search window.
- **Concurrency on Booking Creation:** Using `SELECT ... FOR UPDATE` on the `room_types` row inside a transaction serializes concurrent bookings for the same room type in V1 before introducing explicit per-date `RoomInventory` with `xmin` optimistic concurrency in V3.
- **Unified Error Format (RFC 7807):** Combining FluentValidation via a global `IAsyncActionFilter`, `AddProblemDetails`, `UseStatusCodePages`, and `IExceptionHandler` ensures every validation, conflict, not-found, and unexpected 500 error returns consistent `ProblemDetails` without leaking stack traces.

### What Was Hard / Trade-Offs
- **Deleting a Hotel (`DeleteBehavior.Cascade` vs `Restrict`):** In T05, cascading `Hotel → RoomType` made sense because room types are owned by the hotel and have no independent lifecycle. Once `Booking` was added in T07, blindly cascading to bookings would erase financial/reservation history, so `RoomType → Booking` was set to `DeleteBehavior.Restrict` and `DELETE /hotels/{id}` explicitly returns `409 Conflict` when bookings exist.
- **Empty Query Parameters & Model Binding:** Handling `GET /hotels/search?city=&checkIn=&checkOut=&guests=` required making `Guests`, `Page`, and `PageSize` nullable (`int?`) so empty query values bind cleanly to `null` and fall back to defaults instead of triggering premature binding failures.
- **EF Core LINQ vs `DateOnly.DayNumber`:** `DateOnly.DayNumber` cannot be pushed down inside arbitrary SQL projections, so search availability filters in SQL while exact per-night `AvailableCount` and `Nights` calculations run cleanly in C# on the paged results.
- **Never Leaking Stack Traces in Development:** Passing `Exception` into `ProblemDetailsContext` or relying on default developer exception middleware can expose internal details; logging the exception server-side in `GlobalExceptionHandler` and writing a sanitized `ProblemDetails` body guarantees 500 responses never leak stack traces.
