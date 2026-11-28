using BookingHub.Application.Abstractions.Persistence;
using BookingHub.Application.Common;
using BookingHub.Application.Dtos;
using BookingHub.Application.Services;
using BookingHub.Domain.Entities;
using BookingHub.Domain.ValueObjects;
using Shouldly;

namespace BookingHub.UnitTests.Application;

public sealed class HotelServiceTests
{
    [Fact]
    public async Task GetByIdAsync_ReturnsNotFound_WhenHotelDoesNotExist()
    {
        var service = new HotelService(new FakeHotelRepository(), new FakeUnitOfWork());

        Result<HotelResponse> result = await service.GetByIdAsync(Guid.NewGuid(), CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Type.ShouldBe(ServiceErrorType.NotFound);
    }

    [Fact]
    public async Task DeleteAsync_ReturnsConflict_WhenHotelHasBookings()
    {
        Hotel hotel = BuildHotel();
        var repo = new FakeHotelRepository { HotelForUpdate = hotel, HasBookings = true };
        var uow = new FakeUnitOfWork();
        var service = new HotelService(repo, uow);

        Result result = await service.DeleteAsync(hotel.Id, CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Type.ShouldBe(ServiceErrorType.Conflict);
        repo.RemovedHotels.ShouldBeEmpty();
        uow.CommitCount.ShouldBe(0);
    }

    [Fact]
    public async Task DeleteAsync_MapsForeignKeyConflictExceptionToConflictResult()
    {
        Hotel hotel = BuildHotel();
        var repo = new FakeHotelRepository { HotelForUpdate = hotel, HasBookings = false };
        var uow = new FakeUnitOfWork
        {
            SaveException = new PersistenceConflictException(
                PersistenceConflictKind.ForeignKeyViolation,
                "FK violation",
                new Exception("23503"))
        };
        var service = new HotelService(repo, uow);

        Result result = await service.DeleteAsync(hotel.Id, CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Type.ShouldBe(ServiceErrorType.Conflict);
        result.Error.Title.ShouldBe("Hotel has bookings");
        uow.CommitCount.ShouldBe(0);
    }

    [Fact]
    public async Task CreateRoomTypeAsync_ReturnsConflict_WhenDuplicateNameExists()
    {
        Hotel hotel = BuildHotel();
        var repo = new FakeHotelRepository { HotelForUpdate = hotel, DuplicateRoomTypeName = true };
        var uow = new FakeUnitOfWork();
        var service = new HotelService(repo, uow);

        Result<RoomTypeResponse> result = await service.CreateRoomTypeAsync(
            hotel.Id,
            new CreateRoomTypeRequest
            {
                Name = "Deluxe",
                Capacity = 2,
                PricePerNight = 180m,
                Count = 4
            },
            CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Type.ShouldBe(ServiceErrorType.Conflict);
        result.Error.Title.ShouldBe("Duplicate room type");
        uow.CommitCount.ShouldBe(0);
    }

    [Fact]
    public async Task CreateRoomTypeAsync_MapsUniqueConflictExceptionToConflictResult()
    {
        Hotel hotel = BuildHotel();
        var repo = new FakeHotelRepository { HotelForUpdate = hotel };
        var uow = new FakeUnitOfWork
        {
            SaveException = new PersistenceConflictException(
                PersistenceConflictKind.UniqueViolation,
                "Unique violation",
                new Exception("23505"))
        };
        var service = new HotelService(repo, uow);

        Result<RoomTypeResponse> result = await service.CreateRoomTypeAsync(
            hotel.Id,
            new CreateRoomTypeRequest
            {
                Name = "Suite",
                Capacity = 4,
                PricePerNight = 350m,
                Count = 2
            },
            CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Type.ShouldBe(ServiceErrorType.Conflict);
        result.Error.Title.ShouldBe("Duplicate room type");
        uow.CommitCount.ShouldBe(0);
    }

    [Fact]
    public async Task SearchAsync_CalculatesAvailabilityAndExcludesHotelsWithNoAvailableRooms()
    {
        Guid fullyBookedRoomTypeId = Guid.NewGuid();
        Guid availableRoomTypeId = Guid.NewGuid();

        Hotel bookedOutHotel = BuildHotel("Sold Out Hotel");
        bookedOutHotel.RoomTypes =
        [
            new RoomType
            {
                Id = fullyBookedRoomTypeId,
                HotelId = bookedOutHotel.Id,
                Name = "Double",
                Capacity = 2,
                PricePerNight = 100m,
                Count = 1
            }
        ];

        Hotel availableHotel = BuildHotel("Open Hotel");
        availableHotel.RoomTypes =
        [
            new RoomType
            {
                Id = availableRoomTypeId,
                HotelId = availableHotel.Id,
                Name = "Suite",
                Capacity = 4,
                PricePerNight = 200m,
                Count = 3
            }
        ];

        var checkIn = new DateOnly(2027, 3, 10);
        var checkOut = new DateOnly(2027, 3, 13);

        var repo = new FakeHotelRepository
        {
            SearchResult = new HotelSearchData(
                [bookedOutHotel, availableHotel],
                TotalCount: 2,
                new Dictionary<Guid, IReadOnlyList<DateRange>>
                {
                    [fullyBookedRoomTypeId] = [new DateRange(checkIn, checkOut)],
                    [availableRoomTypeId] = [new DateRange(checkIn, checkIn.AddDays(1))]
                })
        };

        var service = new HotelService(repo, new FakeUnitOfWork());
        PagedResponse<HotelSearchItemResponse> response = await service.SearchAsync(
            new SearchHotelsRequest
            {
                CheckIn = checkIn,
                CheckOut = checkOut,
                Guests = 2
            },
            CancellationToken.None);

        response.Items.Count.ShouldBe(1);
        response.Items[0].Id.ShouldBe(availableHotel.Id);
        response.Items[0].RoomTypes.Single().AvailableCount.ShouldBe(2);
        response.Items[0].RoomTypes.Single().TotalPrice.ShouldBe(600m);
    }

    private static Hotel BuildHotel(string name = "Cairo Palace") =>
        new()
        {
            Id = Guid.NewGuid(),
            Name = name,
            City = "Cairo",
            Address = "10 Nile Corniche",
            Stars = 5
        };

    private sealed class FakeHotelRepository : IHotelRepository
    {
        public Hotel? Hotel { get; init; }
        public Hotel? HotelForUpdate { get; init; }
        public bool Exists { get; init; }
        public bool HasBookings { get; init; }
        public bool DuplicateRoomTypeName { get; init; }
        public HotelSearchData SearchResult { get; init; } =
            new([], 0, new Dictionary<Guid, IReadOnlyList<DateRange>>());
        public List<Hotel> RemovedHotels { get; } = [];

        public Task<IReadOnlyList<Hotel>> GetAllAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Hotel>>([]);

        public Task<Hotel?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(Hotel);

        public Task<Hotel?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(HotelForUpdate);

        public Task<Hotel?> GetByIdNoTrackingAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(Hotel);

        public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(Exists);

        public Task AddAsync(Hotel hotel, CancellationToken cancellationToken) => Task.CompletedTask;

        public void Remove(Hotel hotel) => RemovedHotels.Add(hotel);

        public Task<IReadOnlyList<RoomType>> GetRoomTypesAsync(Guid hotelId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<RoomType>>([]);

        public Task<bool> RoomTypeNameExistsAsync(Guid hotelId, string name, CancellationToken cancellationToken) =>
            Task.FromResult(DuplicateRoomTypeName);

        public Task AddRoomTypeAsync(RoomType roomType, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<bool> HasBookingsAsync(Guid hotelId, CancellationToken cancellationToken) =>
            Task.FromResult(HasBookings);

        public Task<HotelSearchData> SearchAsync(HotelSearchCriteria criteria, CancellationToken cancellationToken) =>
            Task.FromResult(SearchResult);
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public Exception? SaveException { get; init; }
        public int CommitCount { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            if (SaveException is not null)
            {
                throw SaveException;
            }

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
}
