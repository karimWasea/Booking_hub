# Learning Notes

## V1 – Simple CRUD API (Tasks T01–T05)

### What Was Built
- **T01 – Solution & Repo:** Created `BookingHub.sln`, `src/BookingHub.Api` (.NET 10 Web API with Controllers), `.gitignore`, `.editorconfig`, `README.md`, and configured `Microsoft.AspNetCore.OpenApi` + `Scalar.AspNetCore` (`/scalar/v1`).
- **T02 – Docker PostgreSQL:** Running `postgres:17` in Docker (`bookinghub-postgres`) backed by named volume `bookinghub_pgdata`. Kept credentials out of Git by storing `ConnectionStrings:DefaultConnection` in .NET User Secrets.
- **T03 – Hotel Entity & EF Core:** Added `Hotel` (`Id`, `Name`, `City`, `Address`, `Stars`, `Description`) and `AppDbContext` with Fluent API table/length/check constraints (`CK_hotels_stars`), then generated and applied the `AddHotels` migration.
- **T04 – Hotels CRUD:** Implemented `GET /hotels`, `GET /hotels/{id}`, `POST /hotels`, `PUT /hotels/{id}`, and `DELETE /hotels/{id}` with dedicated request/response DTOs so entities are never exposed directly, returning `200`, `201` (with `Location` header), `204`, `400`, and `404`.
- **T05 – Room Types:** Added `RoomType` (`Name`, `Capacity`, `PricePerNight`, `Count`) with a one-to-many relationship to `Hotel`, unique `(HotelId, Name)` index, `GET /hotels/{id}/room-types`, and `POST /hotels/{id}/room-types`.

### Key Decisions & Trade-offs
- **Hotel delete behavior (`DeleteBehavior.Cascade`):** When a hotel is deleted, its `RoomType` rows are cascade-deleted. At this V1 stage, room types are owned by the hotel and no bookings reference them yet, so cascading avoids forcing admins to delete every room type manually and prevents orphaned rows. Once `Booking` records are added (T07+), this should be switched to `DeleteBehavior.Restrict` or soft delete so historical and active reservations are never lost.
- **User Secrets vs `appsettings.Development.json`:** Storing the PostgreSQL password in `dotnet user-secrets` avoids accidentally committing local credentials while keeping `dotnet run` and `dotnet ef` ergonomic in Development.
- **Separate DTOs:** Using `CreateHotelRequest`, `UpdateHotelRequest`, `HotelResponse`, `CreateRoomTypeRequest`, and `RoomTypeResponse` decouples the HTTP contract from EF Core entities and keeps OpenAPI schemas clear.
