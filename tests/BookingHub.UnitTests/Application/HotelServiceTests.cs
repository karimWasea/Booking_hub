using BookingHub.Application.Abstractions.Persistence;
using BookingHub.Application.Dtos;
using BookingHub.Application.Services;
using BookingHub.Domain.Entities;
using BookingHub.Domain.Identifiers;
using BookingHub.Domain.Policies;
using BookingHub.Domain.Primitives;
using BookingHub.Domain.ValueObjects;
using Shouldly;

namespace BookingHub.UnitTests.Application;

public sealed class HotelServiceTests
{
    private static readonly DateTimeOffset FixedNow = new(2027, 1, 10, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task GetByIdAsync_ReturnsNotFound_WhenHotelDoesNotExist()
    {
        var service = CreateService(new FakeHotelRepository(), new FakeUnitOfWork());

        Result<HotelResponse> result = await service.GetByIdAsync(Guid.NewGuid(), CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Type.ShouldBe(ErrorType.NotFound);
    }

    [Fact]
    public async Task CreateAsync_CreatesHotelAndSaves_WhenRequestIsValid()
    {
        var repo = new FakeHotelRepository();
        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, uow);

        Result<HotelResponse> result = await service.CreateAsync(
            new CreateHotelRequest
            {
                Name = "  Nile Grand  ",
                City = "  Cairo ",
                Address = " 10 Corniche Rd ",
                Stars = 5,
                Description = "  Riverside hotel  "
            },
            CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.Name.ShouldBe("Nile Grand");
        result.Value.City.ShouldBe("Cairo");
        result.Value.Address.ShouldBe("10 Corniche Rd");
        result.Value.Stars.ShouldBe(5);
        result.Value.Description.ShouldBe("Riverside hotel");
        repo.AddedHotels.Count.ShouldBe(1);
        uow.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task CreateAsync_ReturnsValidationError_WhenAddressIsBlank()
    {
        var repo = new FakeHotelRepository();
        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, uow);

        Result<HotelResponse> result = await service.CreateAsync(
            new CreateHotelRequest
            {
                Name = "Nile Grand",
                City = "Cairo",
                Address = "   ",
                Stars = 5
            },
            CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Type.ShouldBe(ErrorType.Validation);
        repo.AddedHotels.ShouldBeEmpty();
        uow.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task UpdateAsync_UpdatesDetailsAndSaves_WhenHotelExists()
    {
        Hotel hotel = BuildHotel();
        var repo = new FakeHotelRepository { Hotel = hotel };
        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, uow);

        Result<HotelResponse> result = await service.UpdateAsync(
            hotel.Id.Value,
            new UpdateHotelRequest
            {
                Name = "Renovated Palace",
                City = "Alexandria",
                Address = "42 Seafront Ave",
                Stars = 4,
                Description = "Updated"
            },
            CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.Name.ShouldBe("Renovated Palace");
        result.Value.City.ShouldBe("Alexandria");
        result.Value.Address.ShouldBe("42 Seafront Ave");
        result.Value.Stars.ShouldBe(4);
        uow.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task DeleteAsync_ReturnsConflict_WhenHotelHasBookings()
    {
        Hotel hotel = BuildHotel();
        var repo = new FakeHotelRepository { HotelForUpdate = hotel, HasBookings = true };
        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, uow);

        Result result = await service.DeleteAsync(hotel.Id.Value, CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Type.ShouldBe(ErrorType.Conflict);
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
        var service = CreateService(repo, uow);

        Result result = await service.DeleteAsync(hotel.Id.Value, CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Type.ShouldBe(ErrorType.Conflict);
        result.Error.Title.ShouldBe("Hotel has bookings");
        uow.CommitCount.ShouldBe(0);
    }

    [Fact]
    public async Task CreateRoomTypeAsync_AddsRoomTypeAndCommits_WhenUnique()
    {
        Hotel hotel = BuildHotel();
        var repo = new FakeHotelRepository { HotelForUpdate = hotel };
        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, uow);

        Result<RoomTypeResponse> result = await service.CreateRoomTypeAsync(
            hotel.Id.Value,
            new CreateRoomTypeRequest
            {
                Name = "Deluxe",
                Capacity = 2,
                PricePerNight = 180m,
                Count = 4
            },
            CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.HotelId.ShouldBe(hotel.Id.Value);
        result.Value.Name.ShouldBe("Deluxe");
        result.Value.PricePerNight.ShouldBe(180m);
        result.Value.Currency.ShouldBe("USD");
        repo.AddedRoomTypes.Count.ShouldBe(1);
        uow.SaveCount.ShouldBe(1);
        uow.CommitCount.ShouldBe(1);
    }

    [Fact]
    public async Task CreateRoomTypeAsync_ReturnsConflict_WhenDuplicateNameExistsInAggregate()
    {
        Hotel hotel = BuildHotel();
        hotel.AddRoomType("Deluxe", 2, Money.Of(180m), 4, nowUtc: FixedNow).IsSuccess.ShouldBeTrue();

        var repo = new FakeHotelRepository { HotelForUpdate = hotel };
        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, uow);

        Result<RoomTypeResponse> result = await service.CreateRoomTypeAsync(
            hotel.Id.Value,
            new CreateRoomTypeRequest
            {
                Name = "deluxe",
                Capacity = 2,
                PricePerNight = 200m,
                Count = 2
            },
            CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Type.ShouldBe(ErrorType.Conflict);
        result.Error.Title.ShouldBe("Duplicate room type");
        repo.AddedRoomTypes.ShouldBeEmpty();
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
        var service = CreateService(repo, uow);

        Result<RoomTypeResponse> result = await service.CreateRoomTypeAsync(
            hotel.Id.Value,
            new CreateRoomTypeRequest
            {
                Name = "Suite",
                Capacity = 4,
                PricePerNight = 350m,
                Count = 2
            },
            CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Type.ShouldBe(ErrorType.Conflict);
        result.Error.Title.ShouldBe("Duplicate room type");
        uow.CommitCount.ShouldBe(0);
    }

    [Fact]
    public async Task ChangeRoomTypePriceAsync_UpdatesPriceAndSaves_WhenRoomTypeExists()
    {
        Hotel hotel = BuildHotel();
        RoomType roomType = hotel.AddRoomType("Suite", 4, Money.Of(250m), 2, nowUtc: FixedNow).Value!;

        var repo = new FakeHotelRepository { HotelWithRoomTypes = hotel };
        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, uow);

        Result<RoomTypeResponse> result = await service.ChangeRoomTypePriceAsync(
            hotel.Id.Value,
            roomType.Id.Value,
            new ChangeRoomTypePriceRequest { PricePerNight = 325.50m },
            CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.Id.ShouldBe(roomType.Id.Value);
        result.Value.PricePerNight.ShouldBe(325.50m);
        result.Value.Currency.ShouldBe("USD");
        uow.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task ChangeRoomTypePriceAsync_ReturnsNotFound_WhenRoomTypeDoesNotExistInHotel()
    {
        Hotel hotel = BuildHotel();
        var repo = new FakeHotelRepository { HotelWithRoomTypes = hotel };
        var uow = new FakeUnitOfWork();
        var service = CreateService(repo, uow);

        Result<RoomTypeResponse> result = await service.ChangeRoomTypePriceAsync(
            hotel.Id.Value,
            Guid.NewGuid(),
            new ChangeRoomTypePriceRequest { PricePerNight = 199m },
            CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Type.ShouldBe(ErrorType.NotFound);
        result.Error.Code.ShouldBe("RoomType.NotFound");
        uow.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task SearchAsync_CalculatesAvailabilityFromInventory_AppliesWeekendPricing_AndExcludesSoldOutHotels()
    {
        Hotel bookedOutHotel = BuildHotel("Sold Out Hotel");
        RoomType bookedOutRoomType = bookedOutHotel
            .AddRoomType("Double", capacity: 2, pricePerNight: Money.Of(100m), count: 1, nowUtc: FixedNow)
            .Value!;

        Hotel availableHotel = BuildHotel("Open Hotel");
        RoomType availableRoomType = availableHotel
            .AddRoomType("Suite", capacity: 4, pricePerNight: Money.Of(200m), count: 3, nowUtc: FixedNow)
            .Value!;

        // 2027-03-10 (Wed), 2027-03-11 (Thu), 2027-03-12 (Fri - weekend +20%)
        var checkIn = new DateOnly(2027, 3, 10);
        var checkOut = new DateOnly(2027, 3, 13);

        RoomInventory soldOutNight = RoomInventory.Create(bookedOutRoomType.Id, checkIn.AddDays(1), 1).Value!;
        soldOutNight.Reserve(1).IsSuccess.ShouldBeTrue();

        RoomInventory partiallyBookedNight = RoomInventory.Create(availableRoomType.Id, checkIn, 3).Value!;
        partiallyBookedNight.Reserve(1).IsSuccess.ShouldBeTrue();

        var repo = new FakeHotelRepository
        {
            SearchResult = new HotelSearchData(
                [bookedOutHotel, availableHotel],
                TotalCount: 2,
                new Dictionary<RoomTypeId, IReadOnlyList<RoomInventory>>
                {
                    [bookedOutRoomType.Id] = [soldOutNight],
                    [availableRoomType.Id] = [partiallyBookedNight]
                })
        };

        var service = CreateService(repo, new FakeUnitOfWork());
        PagedResponse<HotelSearchItemResponse> response = await service.SearchAsync(
            new SearchHotelsRequest
            {
                CheckIn = checkIn,
                CheckOut = checkOut,
                Guests = 2
            },
            CancellationToken.None);

        response.Items.Count.ShouldBe(1);
        response.Items[0].Id.ShouldBe(availableHotel.Id.Value);
        AvailableRoomTypeResponse found = response.Items[0].RoomTypes.Single();
        found.AvailableCount.ShouldBe(2);
        found.TotalPrice.ShouldBe(640m); // 200 (Wed) + 200 (Thu) + 240 (Fri)
        found.Currency.ShouldBe("USD");
    }

    [Fact]
    public async Task SearchAsync_ReturnsEmptyPage_WhenDateRangeIsInvalid()
    {
        var service = CreateService(new FakeHotelRepository(), new FakeUnitOfWork());

        PagedResponse<HotelSearchItemResponse> response = await service.SearchAsync(
            new SearchHotelsRequest
            {
                CheckIn = new DateOnly(2027, 3, 15),
                CheckOut = new DateOnly(2027, 3, 15),
                Guests = 2
            },
            CancellationToken.None);

        response.Items.ShouldBeEmpty();
        response.TotalCount.ShouldBe(0);
        response.TotalPages.ShouldBe(0);
    }

    private static HotelService CreateService(FakeHotelRepository repository, FakeUnitOfWork unitOfWork) =>
        new(repository, unitOfWork, new WeekendPricingPolicy(), new FixedTimeProvider(FixedNow));

    private static Hotel BuildHotel(string name = "Cairo Palace") =>
        Hotel.Create(
            name,
            Address.Of("Cairo", "10 Nile Corniche"),
            5,
            nowUtc: FixedNow).Value!;

    private sealed class FakeHotelRepository : IHotelRepository
    {
        public Hotel? Hotel { get; init; }
        public Hotel? HotelWithRoomTypes { get; init; }
        public Hotel? HotelForUpdate { get; init; }
        public bool Exists { get; init; }
        public bool HasBookings { get; init; }
        public bool DuplicateRoomTypeName { get; init; }
        public HotelSearchData SearchResult { get; init; } =
            new([], 0, new Dictionary<RoomTypeId, IReadOnlyList<RoomInventory>>());
        public List<Hotel> AddedHotels { get; } = [];
        public List<Hotel> RemovedHotels { get; } = [];
        public List<RoomType> AddedRoomTypes { get; } = [];

        public Task<IReadOnlyList<Hotel>> GetAllAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Hotel>>([]);

        public Task<Hotel?> GetByIdAsync(HotelId id, CancellationToken cancellationToken) =>
            Task.FromResult(Hotel);

        public Task<Hotel?> GetByIdWithRoomTypesAsync(HotelId id, CancellationToken cancellationToken) =>
            Task.FromResult(HotelWithRoomTypes);

        public Task<Hotel?> GetByIdForUpdateAsync(HotelId id, CancellationToken cancellationToken) =>
            Task.FromResult(HotelForUpdate);

        public Task<Hotel?> GetByIdNoTrackingAsync(HotelId id, CancellationToken cancellationToken) =>
            Task.FromResult(Hotel);

        public Task<bool> ExistsAsync(HotelId id, CancellationToken cancellationToken) =>
            Task.FromResult(Exists);

        public Task AddAsync(Hotel hotel, CancellationToken cancellationToken)
        {
            AddedHotels.Add(hotel);
            return Task.CompletedTask;
        }

        public void Remove(Hotel hotel) => RemovedHotels.Add(hotel);

        public Task<IReadOnlyList<RoomType>> GetRoomTypesAsync(HotelId hotelId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<RoomType>>([]);

        public Task<bool> RoomTypeNameExistsAsync(HotelId hotelId, string name, CancellationToken cancellationToken) =>
            Task.FromResult(DuplicateRoomTypeName);

        public Task AddRoomTypeAsync(RoomType roomType, CancellationToken cancellationToken)
        {
            AddedRoomTypes.Add(roomType);
            return Task.CompletedTask;
        }

        public Task<bool> HasBookingsAsync(HotelId hotelId, CancellationToken cancellationToken) =>
            Task.FromResult(HasBookings);

        public Task<HotelSearchData> SearchAsync(HotelSearchCriteria criteria, CancellationToken cancellationToken) =>
            Task.FromResult(SearchResult);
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
