using System.Reflection;
using BookingHub.Application.Abstractions.Persistence;
using BookingHub.Application.Configuration;
using BookingHub.Application.Dtos;
using BookingHub.Application.Services;
using BookingHub.Domain.Entities;
using BookingHub.Domain.Identifiers;
using BookingHub.Domain.Policies;
using BookingHub.Domain.Primitives;
using BookingHub.Domain.ValueObjects;
using Microsoft.Extensions.Options;
using Shouldly;

namespace BookingHub.UnitTests.Application;

public sealed class BookingServiceTests
{
    private static readonly DateTimeOffset FixedNow = new(2027, 1, 10, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task GetByIdAsync_ReturnsNotFound_WhenBookingDoesNotExist()
    {
        var service = CreateService(new FakeBookingRepository(), new FakeRoomInventoryRepository(), new FakeUnitOfWork());

        Result<BookingResponse> result = await service.GetByIdAsync(Guid.NewGuid(), CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Type.ShouldBe(ErrorType.NotFound);
        result.Error.Code.ShouldBe("Booking.NotFound");
        result.Error.Title.ShouldBe("Booking not found");
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsMappedResponse_WhenBookingExists()
    {
        RoomType roomType = BuildRoomType(capacity: 2, count: 2, pricePerNight: 150m);
        Booking booking = BuildBooking(roomType, checkIn: new DateOnly(2027, 2, 1), confirm: true);
        var repo = new FakeBookingRepository { BookingNoTracking = booking };
        var service = CreateService(repo, new FakeRoomInventoryRepository(), new FakeUnitOfWork());

        Result<BookingResponse> result = await service.GetByIdAsync(booking.Id.Value, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.Id.ShouldBe(booking.Id.Value);
        result.Value.HotelId.ShouldBe(roomType.HotelId.Value);
        result.Value.RoomTypeId.ShouldBe(roomType.Id.Value);
        result.Value.GuestEmail.ShouldBe("karim@example.com");
        result.Value.Currency.ShouldBe("USD");
        result.Value.Status.ShouldBe(BookingStatus.Confirmed);
        result.Value.ConfirmedAtUtc.ShouldNotBeNull();
    }

    [Fact]
    public async Task CreateAsync_ReturnsValidationError_WhenCheckOutIsNotAfterCheckIn()
    {
        var service = CreateService(new FakeBookingRepository(), new FakeRoomInventoryRepository(), new FakeUnitOfWork());
        var request = new CreateBookingRequest
        {
            RoomTypeId = Guid.NewGuid(),
            GuestName = "Karim Naser",
            GuestEmail = "karim@example.com",
            CheckIn = new DateOnly(2027, 2, 10),
            CheckOut = new DateOnly(2027, 2, 10),
            Guests = 1
        };

        Result<BookingResponse> result = await service.CreateAsync(request, CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Type.ShouldBe(ErrorType.Validation);
        result.Error.ValidationErrors!.ShouldContainKey(nameof(CreateBookingRequest.CheckOut));
    }

    [Fact]
    public async Task CreateAsync_ReturnsValidationError_WhenGuestEmailIsInvalid()
    {
        var service = CreateService(new FakeBookingRepository(), new FakeRoomInventoryRepository(), new FakeUnitOfWork());
        var request = new CreateBookingRequest
        {
            RoomTypeId = Guid.NewGuid(),
            GuestName = "Karim Naser",
            GuestEmail = "not-an-email",
            CheckIn = new DateOnly(2027, 2, 1),
            CheckOut = new DateOnly(2027, 2, 3),
            Guests = 1
        };

        Result<BookingResponse> result = await service.CreateAsync(request, CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Type.ShouldBe(ErrorType.Validation);
        result.Error.Code.ShouldBe("Email.InvalidFormat");
    }

    [Fact]
    public async Task CreateAsync_ReturnsValidationError_WhenStayExceedsMaxNights()
    {
        RoomType roomType = BuildRoomType(capacity: 2, count: 2, pricePerNight: 100m);
        var repo = new FakeBookingRepository { RoomType = roomType };
        var service = CreateService(repo, new FakeRoomInventoryRepository(), new FakeUnitOfWork(), maxNights: 7);
        var request = new CreateBookingRequest
        {
            RoomTypeId = roomType.Id.Value,
            GuestName = "Karim Naser",
            GuestEmail = "karim@example.com",
            CheckIn = new DateOnly(2027, 2, 1),
            CheckOut = new DateOnly(2027, 2, 10),
            Guests = 1
        };

        Result<BookingResponse> result = await service.CreateAsync(request, CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Type.ShouldBe(ErrorType.Validation);
        result.Error.ValidationErrors!.ShouldContainKey(nameof(CreateBookingRequest.CheckOut));
        result.Error.Message.ShouldContain("7 night(s)");
    }

    [Fact]
    public async Task CreateAsync_ReturnsNotFound_WhenRoomTypeDoesNotExist()
    {
        var uow = new FakeUnitOfWork();
        var service = CreateService(new FakeBookingRepository(), new FakeRoomInventoryRepository(), uow);
        var request = new CreateBookingRequest
        {
            RoomTypeId = Guid.NewGuid(),
            GuestName = "Karim Naser",
            GuestEmail = "karim@example.com",
            CheckIn = new DateOnly(2027, 2, 1),
            CheckOut = new DateOnly(2027, 2, 3),
            Guests = 1
        };

        Result<BookingResponse> result = await service.CreateAsync(request, CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Type.ShouldBe(ErrorType.NotFound);
        uow.CommitCount.ShouldBe(0);
    }

    [Fact]
    public async Task CreateAsync_ReturnsValidationError_WhenGuestsExceedCapacity()
    {
        RoomType roomType = BuildRoomType(capacity: 2, count: 3, pricePerNight: 150m);
        var repo = new FakeBookingRepository { RoomType = roomType };
        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, new FakeRoomInventoryRepository(), uow);

        var request = new CreateBookingRequest
        {
            RoomTypeId = roomType.Id.Value,
            GuestName = "Karim Naser",
            GuestEmail = "karim@example.com",
            CheckIn = new DateOnly(2027, 2, 1),
            CheckOut = new DateOnly(2027, 2, 3),
            Guests = 3
        };

        Result<BookingResponse> result = await service.CreateAsync(request, CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Type.ShouldBe(ErrorType.Validation);
        result.Error.ValidationErrors!.ShouldContainKey(nameof(CreateBookingRequest.Guests));
        uow.CommitCount.ShouldBe(0);
    }

    [Fact]
    public async Task CreateAsync_ReturnsConflict_WhenRoomTypeIsFullyBookedOnAnyNight()
    {
        RoomType roomType = BuildRoomType(capacity: 2, count: 1, pricePerNight: 150m);
        RoomInventory soldOutNight = RoomInventory.Create(roomType.Id, new DateOnly(2027, 2, 2), 1).Value!;
        soldOutNight.Reserve(1).IsSuccess.ShouldBeTrue();

        var repo = new FakeBookingRepository { RoomType = roomType };
        var inventoryRepo = new FakeRoomInventoryRepository { Existing = [soldOutNight] };
        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, inventoryRepo, uow);

        var request = new CreateBookingRequest
        {
            RoomTypeId = roomType.Id.Value,
            GuestName = "Karim Naser",
            GuestEmail = "karim@example.com",
            CheckIn = new DateOnly(2027, 2, 1),
            CheckOut = new DateOnly(2027, 2, 4),
            Guests = 2
        };

        Result<BookingResponse> result = await service.CreateAsync(request, CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Type.ShouldBe(ErrorType.Conflict);
        result.Error.Code.ShouldBe("Inventory.NoAvailability");
        result.Error.Title.ShouldBe("No rooms available");
        uow.CommitCount.ShouldBe(0);
    }

    [Fact]
    public async Task CreateAsync_ReservesExistingAndCreatesMissingInventories_AppliesWeekendPricing_AndCommits()
    {
        // 2027-02-04 (Thu), 2027-02-05 (Fri - weekend +20%), 2027-02-06 (Sat - weekend +20%)
        RoomType roomType = BuildRoomType(capacity: 2, count: 2, pricePerNight: 100m);
        RoomInventory existingThu = RoomInventory.Create(roomType.Id, new DateOnly(2027, 2, 4), 2).Value!;
        existingThu.Reserve(1).IsSuccess.ShouldBeTrue();

        var repo = new FakeBookingRepository { RoomType = roomType };
        var inventoryRepo = new FakeRoomInventoryRepository { Existing = [existingThu] };
        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, inventoryRepo, uow);

        var request = new CreateBookingRequest
        {
            RoomTypeId = roomType.Id.Value,
            GuestName = "  Karim Naser  ",
            GuestEmail = "  karim@example.com  ",
            CheckIn = new DateOnly(2027, 2, 4),
            CheckOut = new DateOnly(2027, 2, 7),
            Guests = 2
        };

        Result<BookingResponse> result = await service.CreateAsync(request, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.GuestName.ShouldBe("Karim Naser");
        result.Value.GuestEmail.ShouldBe("karim@example.com");
        result.Value.Nights.ShouldBe(3);
        result.Value.TotalPrice.ShouldBe(340m); // 100 (Thu) + 120 (Fri) + 120 (Sat)
        result.Value.Currency.ShouldBe("USD");
        result.Value.Status.ShouldBe(BookingStatus.Confirmed);
        result.Value.CreatedAtUtc.ShouldBe(FixedNow);
        result.Value.ConfirmedAtUtc.ShouldBe(FixedNow);

        existingThu.ReservedCount.ShouldBe(2);
        inventoryRepo.AddedInventories.Count.ShouldBe(2);
        inventoryRepo.AddedInventories.ShouldAllBe(inv => inv.ReservedCount == 1 && inv.TotalCount == 2);
        repo.AddedBookings.Count.ShouldBe(1);
        uow.SaveCount.ShouldBe(1);
        uow.CommitCount.ShouldBe(1);
    }

    [Theory]
    [InlineData(PersistenceConflictKind.ConcurrencyConflict)]
    [InlineData(PersistenceConflictKind.UniqueViolation)]
    public async Task CreateAsync_MapsPersistenceConflict_ToConflictResult(PersistenceConflictKind conflictKind)
    {
        RoomType roomType = BuildRoomType(capacity: 2, count: 1, pricePerNight: 120m);
        var repo = new FakeBookingRepository { RoomType = roomType };
        var inventoryRepo = new FakeRoomInventoryRepository();
        var uow = new FakeUnitOfWork
        {
            SaveException = new PersistenceConflictException(
                conflictKind,
                "Concurrent inventory update",
                new Exception("concurrency"))
        };
        var service = CreateService(repo, inventoryRepo, uow);

        var request = new CreateBookingRequest
        {
            RoomTypeId = roomType.Id.Value,
            GuestName = "Karim Naser",
            GuestEmail = "karim@example.com",
            CheckIn = new DateOnly(2027, 2, 1),
            CheckOut = new DateOnly(2027, 2, 3),
            Guests = 1
        };

        Result<BookingResponse> result = await service.CreateAsync(request, CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Type.ShouldBe(ErrorType.Conflict);
        result.Error.Code.ShouldBe("Inventory.ConcurrencyConflict");
        result.Error.Title.ShouldBe("No rooms available");
        uow.CommitCount.ShouldBe(0);
    }

    [Fact]
    public async Task CancelAsync_ReturnsConflictWithDeadlineMessage_WhenCancellationWindowClosedWithPositiveHours()
    {
        RoomType roomType = BuildRoomType(capacity: 2, count: 2, pricePerNight: 100m);
        Booking booking = BuildBooking(roomType, checkIn: new DateOnly(2027, 1, 10), confirm: true);
        var repo = new FakeBookingRepository { BookingForUpdate = booking };
        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, new FakeRoomInventoryRepository(), uow, cancellationHours: 24);

        Result<BookingResponse> result = await service.CancelAsync(booking.Id.Value, CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Type.ShouldBe(ErrorType.Conflict);
        result.Error.Title.ShouldBe("Cancellation window closed");
        result.Error.Message.ShouldContain("2027-01-10 00:00 UTC");
        uow.CommitCount.ShouldBe(0);
    }

    [Fact]
    public async Task CancelAsync_ReturnsConflict_WhenBookingIsAlreadyCancelled()
    {
        RoomType roomType = BuildRoomType(capacity: 2, count: 2, pricePerNight: 100m);
        Booking booking = BuildBooking(roomType, checkIn: new DateOnly(2027, 1, 20), confirm: true);
        booking.Cancel(FixedNow.AddDays(-1), new StandardCancellationPolicy(48, 24)).IsSuccess.ShouldBeTrue();

        var repo = new FakeBookingRepository { BookingForUpdate = booking };
        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, new FakeRoomInventoryRepository(), uow, cancellationHours: 24);

        Result<BookingResponse> result = await service.CancelAsync(booking.Id.Value, CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Type.ShouldBe(ErrorType.Conflict);
        result.Error.Title.ShouldBe("Booking already cancelled");
        uow.CommitCount.ShouldBe(0);
    }

    [Fact]
    public async Task CancelAsync_CancelsFreeAndReleasesInventory_WhenBeforeFreeCancellationWindow()
    {
        RoomType roomType = BuildRoomType(capacity: 2, count: 2, pricePerNight: 100m);
        var checkIn = new DateOnly(2027, 1, 20);
        Booking booking = BuildBooking(roomType, checkIn: checkIn, confirm: true);

        RoomInventory night1 = RoomInventory.Create(roomType.Id, checkIn, 2).Value!;
        RoomInventory night2 = RoomInventory.Create(roomType.Id, checkIn.AddDays(1), 2).Value!;
        night1.Reserve(1).IsSuccess.ShouldBeTrue();
        night2.Reserve(1).IsSuccess.ShouldBeTrue();

        var repo = new FakeBookingRepository { BookingForUpdate = booking };
        var inventoryRepo = new FakeRoomInventoryRepository { Existing = [night1, night2] };
        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, inventoryRepo, uow, freeCancellationHours: 48, cancellationHours: 24);

        Result<BookingResponse> result = await service.CancelAsync(booking.Id.Value, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.Status.ShouldBe(BookingStatus.Cancelled);
        result.Value.CancelledAtUtc.ShouldBe(FixedNow);
        result.Value.CancellationFee.ShouldBe(0m);
        night1.ReservedCount.ShouldBe(0);
        night2.ReservedCount.ShouldBe(0);
        uow.SaveCount.ShouldBe(1);
        uow.CommitCount.ShouldBe(1);
    }

    [Fact]
    public async Task CancelAsync_ChargesOneNightFee_WhenInsideLateCancellationWindow()
    {
        RoomType roomType = BuildRoomType(capacity: 2, count: 2, pricePerNight: 100m);
        // CheckIn = 2027-01-12; free deadline = 2027-01-10 00:00 UTC; cutoff = 2027-01-12 00:00 UTC
        // FixedNow = 2027-01-10 12:00 UTC -> inside fee window
        Booking booking = BuildBooking(roomType, checkIn: new DateOnly(2027, 1, 12), confirm: true);
        var repo = new FakeBookingRepository { BookingForUpdate = booking };
        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, new FakeRoomInventoryRepository(), uow, freeCancellationHours: 48, cancellationHours: 24);

        Result<BookingResponse> result = await service.CancelAsync(booking.Id.Value, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.Status.ShouldBe(BookingStatus.Cancelled);
        result.Value.CancellationFee.ShouldBe(100m);
        uow.SaveCount.ShouldBe(1);
        uow.CommitCount.ShouldBe(1);
    }

    [Fact]
    public async Task CancelAsync_MapsConcurrencyConflict_ToConflictResult()
    {
        RoomType roomType = BuildRoomType(capacity: 2, count: 2, pricePerNight: 100m);
        Booking booking = BuildBooking(roomType, checkIn: new DateOnly(2027, 1, 20), confirm: true);
        var repo = new FakeBookingRepository { BookingForUpdate = booking };
        var uow = new FakeUnitOfWork
        {
            SaveException = new PersistenceConflictException(
                PersistenceConflictKind.ConcurrencyConflict,
                "Row version mismatch",
                new Exception("xmin"))
        };
        var service = CreateService(repo, new FakeRoomInventoryRepository(), uow);

        Result<BookingResponse> result = await service.CancelAsync(booking.Id.Value, CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Type.ShouldBe(ErrorType.Conflict);
        result.Error.Code.ShouldBe("Booking.ConcurrencyConflict");
        uow.CommitCount.ShouldBe(0);
    }

    [Fact]
    public async Task CompleteAsync_ReturnsNotFound_WhenBookingDoesNotExist()
    {
        var service = CreateService(new FakeBookingRepository(), new FakeRoomInventoryRepository(), new FakeUnitOfWork());

        Result<BookingResponse> result = await service.CompleteAsync(Guid.NewGuid(), CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Type.ShouldBe(ErrorType.NotFound);
    }

    [Fact]
    public async Task CompleteAsync_CompletesConfirmedBookingAndSaves()
    {
        RoomType roomType = BuildRoomType(capacity: 2, count: 2, pricePerNight: 100m);
        Booking booking = BuildBooking(roomType, checkIn: new DateOnly(2027, 1, 1), confirm: true);
        var repo = new FakeBookingRepository { BookingForUpdate = booking };
        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, new FakeRoomInventoryRepository(), uow);

        Result<BookingResponse> result = await service.CompleteAsync(booking.Id.Value, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.Status.ShouldBe(BookingStatus.Completed);
        result.Value.CompletedAtUtc.ShouldBe(FixedNow);
        uow.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task CompleteAsync_ReturnsConflict_WhenBookingIsAlreadyCancelled()
    {
        RoomType roomType = BuildRoomType(capacity: 2, count: 2, pricePerNight: 100m);
        Booking booking = BuildBooking(roomType, checkIn: new DateOnly(2027, 1, 20), confirm: true);
        booking.Cancel(FixedNow.AddDays(-1), new StandardCancellationPolicy(48, 24)).IsSuccess.ShouldBeTrue();

        var repo = new FakeBookingRepository { BookingForUpdate = booking };
        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, new FakeRoomInventoryRepository(), uow);

        Result<BookingResponse> result = await service.CompleteAsync(booking.Id.Value, CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Type.ShouldBe(ErrorType.Conflict);
        result.Error.Code.ShouldBe("Booking.InvalidTransition");
        uow.SaveCount.ShouldBe(0);
    }

    private static BookingService CreateService(
        FakeBookingRepository repository,
        FakeRoomInventoryRepository inventoryRepository,
        FakeUnitOfWork unitOfWork,
        int maxNights = 30,
        int cancellationHours = 24,
        int freeCancellationHours = 48) =>
        new(
            repository,
            inventoryRepository,
            unitOfWork,
            new WeekendPricingPolicy(),
            new StandardCancellationPolicy(freeCancellationHours, cancellationHours),
            Options.Create(new BookingOptions
            {
                MaxNights = maxNights,
                CancellationHours = cancellationHours,
                FreeCancellationHours = freeCancellationHours
            }),
            new FixedTimeProvider(FixedNow));

    private static RoomType BuildRoomType(int capacity, int count, decimal pricePerNight)
    {
        Hotel hotel = Hotel.Create(
            "Nile Grand",
            Address.Of("Cairo", "1 Corniche Rd"),
            5,
            nowUtc: FixedNow).Value!;

        return hotel.AddRoomType(
            "Double",
            capacity,
            Money.Of(pricePerNight),
            count,
            nowUtc: FixedNow).Value!;
    }

    private static Booking BuildBooking(RoomType roomType, DateOnly checkIn, bool confirm)
    {
        Booking booking = Booking.Create(
            roomType.Id,
            "Karim Naser",
            Email.Of("karim@example.com"),
            DateRange.Of(checkIn, checkIn.AddDays(2)),
            guests: 2,
            roomCapacity: roomType.Capacity,
            pricePerNight: roomType.PricePerNight,
            pricingPolicy: new WeekendPricingPolicy(),
            maxNights: 30,
            nowUtc: FixedNow.AddDays(-5)).Value!;

        if (confirm)
        {
            booking.Confirm(FixedNow.AddDays(-5)).IsSuccess.ShouldBeTrue();
        }

        typeof(Booking)
            .GetProperty(nameof(Booking.RoomType), BindingFlags.Public | BindingFlags.Instance)!
            .SetValue(booking, roomType);

        return booking;
    }

    private sealed class FakeBookingRepository : IBookingRepository
    {
        public Booking? BookingNoTracking { get; init; }
        public Booking? BookingForUpdate { get; init; }
        public RoomType? RoomType { get; init; }
        public List<Booking> AddedBookings { get; } = [];

        public Task<Booking?> GetByIdNoTrackingAsync(BookingId id, CancellationToken cancellationToken) =>
            Task.FromResult(BookingNoTracking);

        public Task<Booking?> GetByIdAsync(BookingId id, CancellationToken cancellationToken) =>
            Task.FromResult(BookingForUpdate);

        public Task<RoomType?> GetRoomTypeWithHotelNoTrackingAsync(
            RoomTypeId roomTypeId,
            CancellationToken cancellationToken) =>
            Task.FromResult(RoomType);

        public Task AddAsync(Booking booking, CancellationToken cancellationToken)
        {
            AddedBookings.Add(booking);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeRoomInventoryRepository : IRoomInventoryRepository
    {
        public IReadOnlyList<RoomInventory> Existing { get; init; } = [];
        public List<RoomInventory> AddedInventories { get; } = [];

        public Task<IReadOnlyList<RoomInventory>> GetForStayAsync(
            RoomTypeId roomTypeId,
            DateRange stay,
            CancellationToken cancellationToken) =>
            Task.FromResult(Existing);

        public Task AddRangeAsync(IEnumerable<RoomInventory> inventories, CancellationToken cancellationToken)
        {
            AddedInventories.AddRange(inventories);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public Exception? SaveException { get; init; }
        public int SaveCount { get; private set; }
        public int CommitCount { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            if (SaveException is not null)
            {
                throw SaveException;
            }

            SaveCount++;
            return Task.FromResult(1);
        }

        public Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IUnitOfWorkTransaction>(new FakeTransaction(this));

        private sealed class FakeTransaction(FakeUnitOfWork owner) : IUnitOfWorkTransaction
        {
            public Task CommitAsync(CancellationToken cancellationToken = default)
            {
                owner.CommitCount++;
                return Task.CompletedTask;
            }

            public Task RollbackAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
