using BookingHub.Application.Abstractions.Persistence;
using BookingHub.Application.Common;
using BookingHub.Application.Configuration;
using BookingHub.Application.Dtos;
using BookingHub.Application.Services;
using BookingHub.Domain.Entities;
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
        var service = CreateService(new FakeBookingRepository(), new FakeUnitOfWork());

        Result<BookingResponse> result = await service.GetByIdAsync(Guid.NewGuid(), CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Type.ShouldBe(ServiceErrorType.NotFound);
        result.Error.Title.ShouldBe("Booking not found");
    }

    [Fact]
    public async Task CreateAsync_ReturnsValidationError_WhenCheckOutIsNotAfterCheckIn()
    {
        var service = CreateService(new FakeBookingRepository(), new FakeUnitOfWork());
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
        result.Error!.Type.ShouldBe(ServiceErrorType.Validation);
        result.Error.ValidationErrors!.ShouldContainKey(nameof(CreateBookingRequest.CheckOut));
    }

    [Fact]
    public async Task CreateAsync_ReturnsValidationError_WhenStayExceedsMaxNights()
    {
        var service = CreateService(new FakeBookingRepository(), new FakeUnitOfWork(), maxNights: 7);
        var request = new CreateBookingRequest
        {
            RoomTypeId = Guid.NewGuid(),
            GuestName = "Karim Naser",
            GuestEmail = "karim@example.com",
            CheckIn = new DateOnly(2027, 2, 1),
            CheckOut = new DateOnly(2027, 2, 10),
            Guests = 1
        };

        Result<BookingResponse> result = await service.CreateAsync(request, CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Type.ShouldBe(ServiceErrorType.Validation);
        result.Error.Detail.ShouldContain("7 night(s)");
    }

    [Fact]
    public async Task CreateAsync_ReturnsNotFound_WhenRoomTypeDoesNotExist()
    {
        var uow = new FakeUnitOfWork();
        var service = CreateService(new FakeBookingRepository(), uow);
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
        result.Error!.Type.ShouldBe(ServiceErrorType.NotFound);
        uow.CommitCount.ShouldBe(0);
    }

    [Fact]
    public async Task CreateAsync_ReturnsValidationError_WhenGuestsExceedCapacity()
    {
        RoomType roomType = BuildRoomType(capacity: 2, count: 3, pricePerNight: 150m);
        var repo = new FakeBookingRepository { RoomType = roomType };
        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, uow);

        var request = new CreateBookingRequest
        {
            RoomTypeId = roomType.Id,
            GuestName = "Karim Naser",
            GuestEmail = "karim@example.com",
            CheckIn = new DateOnly(2027, 2, 1),
            CheckOut = new DateOnly(2027, 2, 3),
            Guests = 3
        };

        Result<BookingResponse> result = await service.CreateAsync(request, CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Type.ShouldBe(ServiceErrorType.Validation);
        result.Error.ValidationErrors!.ShouldContainKey(nameof(CreateBookingRequest.Guests));
        uow.CommitCount.ShouldBe(0);
    }

    [Fact]
    public async Task CreateAsync_ReturnsConflict_WhenRoomTypeIsFullyBooked()
    {
        RoomType roomType = BuildRoomType(capacity: 2, count: 1, pricePerNight: 150m);
        var repo = new FakeBookingRepository
        {
            RoomType = roomType,
            Overlapping = [new DateRange(new DateOnly(2027, 2, 2), new DateOnly(2027, 2, 5))]
        };
        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, uow);

        var request = new CreateBookingRequest
        {
            RoomTypeId = roomType.Id,
            GuestName = "Karim Naser",
            GuestEmail = "karim@example.com",
            CheckIn = new DateOnly(2027, 2, 1),
            CheckOut = new DateOnly(2027, 2, 4),
            Guests = 2
        };

        Result<BookingResponse> result = await service.CreateAsync(request, CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Type.ShouldBe(ServiceErrorType.Conflict);
        result.Error.Title.ShouldBe("No rooms available");
        uow.CommitCount.ShouldBe(0);
    }

    [Fact]
    public async Task CreateAsync_SavesAndCommits_WhenRoomsAreAvailable()
    {
        RoomType roomType = BuildRoomType(capacity: 2, count: 2, pricePerNight: 120m);
        var repo = new FakeBookingRepository
        {
            RoomType = roomType,
            Overlapping = [new DateRange(new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 4))]
        };
        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, uow);

        var request = new CreateBookingRequest
        {
            RoomTypeId = roomType.Id,
            GuestName = "  Karim Naser  ",
            GuestEmail = "  karim@example.com  ",
            CheckIn = new DateOnly(2027, 2, 1),
            CheckOut = new DateOnly(2027, 2, 4),
            Guests = 2
        };

        Result<BookingResponse> result = await service.CreateAsync(request, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.GuestName.ShouldBe("Karim Naser");
        result.Value.GuestEmail.ShouldBe("karim@example.com");
        result.Value.Nights.ShouldBe(3);
        result.Value.TotalPrice.ShouldBe(360m);
        result.Value.Status.ShouldBe(BookingStatus.Confirmed);
        result.Value.CreatedAtUtc.ShouldBe(FixedNow);
        repo.AddedBookings.Count.ShouldBe(1);
        uow.SaveCount.ShouldBe(1);
        uow.CommitCount.ShouldBe(1);
    }

    [Fact]
    public async Task CancelAsync_ReturnsConflictWithDeadlineMessage_WhenCancellationWindowClosedWithPositiveHours()
    {
        RoomType roomType = BuildRoomType(capacity: 2, count: 2, pricePerNight: 100m);
        Booking booking = BuildBooking(roomType, checkIn: new DateOnly(2027, 1, 10), BookingStatus.Confirmed);
        var repo = new FakeBookingRepository { BookingForCancellation = booking };
        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, uow, cancellationHours: 24);

        Result<BookingResponse> result = await service.CancelAsync(booking.Id, CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Type.ShouldBe(ServiceErrorType.Conflict);
        result.Error.Title.ShouldBe("Cancellation window closed");
        result.Error.Detail.ShouldContain("2027-01-10 00:00 UTC");
        uow.CommitCount.ShouldBe(0);
    }

    [Fact]
    public async Task CancelAsync_ReturnsConflict_WhenBookingIsAlreadyCancelled()
    {
        RoomType roomType = BuildRoomType(capacity: 2, count: 2, pricePerNight: 100m);
        Booking booking = BuildBooking(roomType, checkIn: new DateOnly(2027, 1, 20), BookingStatus.Cancelled);
        var repo = new FakeBookingRepository { BookingForCancellation = booking };
        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, uow, cancellationHours: 24);

        Result<BookingResponse> result = await service.CancelAsync(booking.Id, CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Type.ShouldBe(ServiceErrorType.Conflict);
        result.Error.Title.ShouldBe("Booking already cancelled");
        uow.CommitCount.ShouldBe(0);
    }

    [Fact]
    public async Task CancelAsync_CancelsSavesAndCommits_WhenBeforeDeadline()
    {
        RoomType roomType = BuildRoomType(capacity: 2, count: 2, pricePerNight: 100m);
        Booking booking = BuildBooking(roomType, checkIn: new DateOnly(2027, 1, 20), BookingStatus.Confirmed);
        var repo = new FakeBookingRepository { BookingForCancellation = booking };
        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, uow, cancellationHours: 24);

        Result<BookingResponse> result = await service.CancelAsync(booking.Id, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.Status.ShouldBe(BookingStatus.Cancelled);
        result.Value.CancelledAtUtc.ShouldBe(FixedNow);
        uow.SaveCount.ShouldBe(1);
        uow.CommitCount.ShouldBe(1);
    }

    private static BookingService CreateService(
        FakeBookingRepository repository,
        FakeUnitOfWork unitOfWork,
        int maxNights = 30,
        int cancellationHours = 24) =>
        new(
            repository,
            unitOfWork,
            Options.Create(new BookingOptions
            {
                MaxNights = maxNights,
                CancellationHours = cancellationHours
            }),
            new FixedTimeProvider(FixedNow));

    private static RoomType BuildRoomType(int capacity, int count, decimal pricePerNight)
    {
        var hotel = new Hotel
        {
            Id = Guid.NewGuid(),
            Name = "Nile Grand",
            City = "Cairo",
            Address = "1 Corniche Rd",
            Stars = 5
        };

        return new RoomType
        {
            Id = Guid.NewGuid(),
            HotelId = hotel.Id,
            Hotel = hotel,
            Name = "Double",
            Capacity = capacity,
            Count = count,
            PricePerNight = pricePerNight
        };
    }

    private static Booking BuildBooking(RoomType roomType, DateOnly checkIn, BookingStatus status) =>
        new()
        {
            Id = Guid.NewGuid(),
            RoomTypeId = roomType.Id,
            RoomType = roomType,
            GuestName = "Karim Naser",
            GuestEmail = "karim@example.com",
            CheckIn = checkIn,
            CheckOut = checkIn.AddDays(2),
            Guests = 2,
            TotalPrice = roomType.PricePerNight * 2,
            Status = status,
            CreatedAtUtc = FixedNow.AddDays(-5)
        };

    private sealed class FakeBookingRepository : IBookingRepository
    {
        public Booking? BookingNoTracking { get; init; }
        public Booking? BookingForCancellation { get; init; }
        public RoomType? RoomType { get; init; }
        public IReadOnlyList<DateRange> Overlapping { get; init; } = [];
        public List<Booking> AddedBookings { get; } = [];

        public Task<Booking?> GetByIdNoTrackingAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(BookingNoTracking);

        public Task<Booking?> GetForCancellationAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(BookingForCancellation);

        public Task<RoomType?> GetRoomTypeForUpdateAsync(Guid roomTypeId, CancellationToken cancellationToken) =>
            Task.FromResult(RoomType);

        public Task<IReadOnlyList<DateRange>> GetOverlappingBookingsAsync(
            Guid roomTypeId,
            DateOnly checkIn,
            DateOnly checkOut,
            CancellationToken cancellationToken) =>
            Task.FromResult(Overlapping);

        public Task AddAsync(Booking booking, CancellationToken cancellationToken)
        {
            AddedBookings.Add(booking);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveCount { get; private set; }
        public int CommitCount { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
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
