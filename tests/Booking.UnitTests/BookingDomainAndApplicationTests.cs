using BookingHub.BuildingBlocks.Application.Abstractions.Persistence;
using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.Modules.Booking.Application.Abstractions;
using BookingHub.Modules.Booking.Application.Configuration;
using BookingHub.Modules.Booking.Application.Events;
using BookingHub.Modules.Booking.Application.Features.Bookings.CancelBooking;
using BookingHub.Modules.Booking.Application.Features.Bookings.CompleteBooking;
using BookingHub.Modules.Booking.Application.Features.Bookings.CreateBooking;
using BookingHub.Modules.Booking.Domain.Entities;
using BookingHub.Modules.Booking.Domain.Identifiers;
using BookingHub.Modules.Booking.Domain.Policies;
using BookingHub.Modules.Booking.Domain.Services;
using BookingHub.Modules.Booking.Domain.ValueObjects;
using BookingHub.Modules.Catalog.Contracts;
using Microsoft.Extensions.Options;
using Shouldly;
using BookingEntity = BookingHub.Modules.Booking.Domain.Entities.Booking;

namespace Booking.UnitTests;

public sealed class BookingDomainAndApplicationTests
{
    private sealed class InMemoryBookingRepo : IBookingRepository
    {
        public Dictionary<BookingId, BookingEntity> Store { get; } = [];

        public Task<BookingEntity?> GetByIdAsync(BookingId id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Store.GetValueOrDefault(id));

        public Task AddAsync(BookingEntity booking, CancellationToken cancellationToken = default)
        {
            Store[booking.Id] = booking;
            return Task.CompletedTask;
        }
    }

    private sealed class InMemoryInventoryRepo : IRoomInventoryRepository
    {
        public List<RoomInventory> Store { get; } = [];

        public Task<IReadOnlyList<RoomInventory>> GetForStayAsync(RoomTypeRefId roomTypeId, DateRange stay, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<RoomInventory>>(Store
                .Where(x => x.RoomTypeId == roomTypeId && x.Date >= stay.CheckIn && x.Date < stay.CheckOut)
                .ToList());

        public Task AddRangeAsync(IEnumerable<RoomInventory> inventories, CancellationToken cancellationToken = default)
        {
            Store.AddRange(inventories);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeCatalogApi(CatalogRoomTypeDto? roomType) : ICatalogApi
    {
        public Task<CatalogRoomTypeDto?> GetRoomTypeAsync(Guid roomTypeId, CancellationToken cancellationToken = default) =>
            Task.FromResult(roomType is not null && roomType.RoomTypeId == roomTypeId ? roomType : null);

        public Task<CatalogHotelSummaryDto?> GetHotelSummaryAsync(Guid hotelId, CancellationToken cancellationToken = default) =>
            Task.FromResult<CatalogHotelSummaryDto?>(null);

        public Task<IReadOnlyList<CatalogHotelSnapshotDto>> GetAllHotelSnapshotsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CatalogHotelSnapshotDto>>([]);
    }

    private sealed class FakeBookingUow : IBookingUnitOfWork
    {
        public int SaveCount { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCount++;
            return Task.FromResult(1);
        }

        public Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    [Fact]
    public void WeekendPricingAndCancellationPolicies_EvaluateEdgeCases()
    {
        WeekendPricingPolicy pricing = new();
        // Fri 2026-12-11 + Sat 2026-12-12 (+20% each) + Sun 2026-12-13 = 120 + 120 + 100 = 340
        Money weekendTotal = pricing.CalculateTotalPrice(
            Money.Of(100m),
            DateRange.Of(new DateOnly(2026, 12, 11), new DateOnly(2026, 12, 14)));
        weekendTotal.Amount.ShouldBe(340.00m);

        StandardCancellationPolicy cancellation = new(freeCancellationHours: 48, cancellationCutoffHours: 0);
        DateOnly checkIn = new(2026, 12, 20);

        // 72h before check-in -> free
        CancellationEvaluation free = cancellation.Evaluate(
            checkIn, Money.Of(150m), new DateTimeOffset(2026, 12, 17, 0, 0, 0, TimeSpan.Zero));
        free.IsAllowed.ShouldBeTrue();
        free.Fee.Amount.ShouldBe(0m);

        // 24h before check-in -> 1 night fee
        CancellationEvaluation fee = cancellation.Evaluate(
            checkIn, Money.Of(150m), new DateTimeOffset(2026, 12, 19, 0, 0, 0, TimeSpan.Zero));
        fee.IsAllowed.ShouldBeTrue();
        fee.Fee.Amount.ShouldBe(150m);

        // Day after check-in -> denied
        CancellationEvaluation denied = cancellation.Evaluate(
            checkIn, Money.Of(150m), new DateTimeOffset(2026, 12, 21, 1, 0, 0, TimeSpan.Zero));
        denied.IsAllowed.ShouldBeFalse();
    }

    [Fact]
    public void BookingStateMachine_AndRoomInventory_EnforceTransitionsAndBounds()
    {
        DateTimeOffset now = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        DateRange stay = DateRange.Of(new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 17));

        BookingEntity booking = BookingEntity.Create(
            HotelRefId.From(Guid.CreateVersion7()),
            "Nile Palace",
            "Cairo",
            RoomTypeRefId.From(Guid.CreateVersion7()),
            "Double",
            "Alice",
            Email.Of("alice@example.com"),
            stay,
            guests: 2,
            roomCapacity: 2,
            Money.Of(100m),
            new WeekendPricingPolicy(),
            maxNights: 30,
            now).Value!;

        booking.Status.ShouldBe(BookingStatus.Pending);
        booking.TotalPrice.Amount.ShouldBe(300m);

        booking.Confirm(now).IsSuccess.ShouldBeTrue();
        booking.Status.ShouldBe(BookingStatus.Confirmed);

        booking.Complete(now).IsSuccess.ShouldBeTrue();
        booking.Status.ShouldBe(BookingStatus.Completed);

        // Cannot cancel completed booking
        booking.Cancel(now, new StandardCancellationPolicy()).IsFailure.ShouldBeTrue();

        RoomInventory inv = RoomInventory.Create(RoomTypeRefId.From(Guid.CreateVersion7()), stay.CheckIn, 1).Value!;
        inv.Reserve(1).IsSuccess.ShouldBeTrue();
        inv.Reserve(1).IsFailure.ShouldBeTrue();
        inv.Release(1).IsSuccess.ShouldBeTrue();
        inv.Release(1).IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void DateRangeEmailAndRoomAvailability_ValidateCorrectly()
    {
        DateRange.Create(new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 10)).IsFailure.ShouldBeTrue();
        Email.Create("not-an-email").IsFailure.ShouldBeTrue();

        DateRange target = DateRange.Of(new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 15));
        int occupied = RoomAvailability.GetMaxOccupiedRooms(target, [
            DateRange.Of(new DateOnly(2026, 12, 9), new DateOnly(2026, 12, 12)),
            DateRange.Of(new DateOnly(2026, 12, 11), new DateOnly(2026, 12, 14))
        ]);
        occupied.ShouldBe(2);
        BookingPolicy.CalculateNights(target.CheckIn, target.CheckOut).ShouldBe(5);
    }

    [Fact]
    public async Task CreateCancelAndCompleteHandlers_CoordinateViaCatalogContract()
    {
        Guid hotelId = Guid.CreateVersion7();
        Guid roomTypeId = Guid.CreateVersion7();
        CatalogRoomTypeDto roomTypeDto = new(roomTypeId, hotelId, "Nile Palace", "Cairo", "Double", 2, 120m, "USD", 1);

        InMemoryBookingRepo bookingRepo = new();
        InMemoryInventoryRepo invRepo = new();
        FakeBookingUow uow = new();
        IOptions<BookingOptions> opts = Options.Create(new BookingOptions { MaxNights = 30, CancellationHours = 0, FreeCancellationHours = 48 });

        CreateBookingCommandHandler createHandler = new(
            bookingRepo, invRepo, new FakeCatalogApi(roomTypeDto), uow,
            new WeekendPricingPolicy(), opts, TimeProvider.System);

        DateOnly checkIn = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(14);
        DateOnly checkOut = checkIn.AddDays(2);

        Result<Guid> created = await createHandler.Handle(
            new CreateBookingCommand(roomTypeId, "Alice", "alice@example.com", checkIn, checkOut, 2),
            CancellationToken.None);
        created.IsSuccess.ShouldBeTrue();
        invRepo.Store.Count.ShouldBe(2);
        invRepo.Store.All(i => i.ReservedCount == 1).ShouldBeTrue();

        // Second booking for last room fails with Conflict
        Result<Guid> conflict = await createHandler.Handle(
            new CreateBookingCommand(roomTypeId, "Bob", "bob@example.com", checkIn, checkOut, 2),
            CancellationToken.None);
        conflict.IsFailure.ShouldBeTrue();
        conflict.Error!.Type.ShouldBe(ErrorType.Conflict);

        // Cancel releases inventory
        CancelBookingCommandHandler cancelHandler = new(
            bookingRepo, invRepo, uow, new StandardCancellationPolicy(48, 0), TimeProvider.System);
        Result<Guid> cancelled = await cancelHandler.Handle(new CancelBookingCommand(created.Value), CancellationToken.None);
        cancelled.IsSuccess.ShouldBeTrue();
        invRepo.Store.All(i => i.ReservedCount == 0).ShouldBeTrue();

        // Rebook and complete
        Result<Guid> rebooked = await createHandler.Handle(
            new CreateBookingCommand(roomTypeId, "Bob", "bob@example.com", checkIn, checkOut, 1),
            CancellationToken.None);
        rebooked.IsSuccess.ShouldBeTrue();

        CompleteBookingCommandHandler completeHandler = new(bookingRepo, uow, TimeProvider.System);
        Result<Guid> completed = await completeHandler.Handle(new CompleteBookingCommand(rebooked.Value), CancellationToken.None);
        completed.IsSuccess.ShouldBeTrue();

        // Domain event mapper covers every event raised
        BookingDomainEventMapper mapper = new();
        BookingEntity entity = bookingRepo.Store[BookingId.From(rebooked.Value)];
        foreach (IDomainEvent evt in entity.DomainEvents)
        {
            mapper.TryMap(evt).ShouldNotBeNull();
        }
    }
}
