using BookingHub.Application.Abstractions.Caching;
using BookingHub.Application.Abstractions.Persistence;
using BookingHub.Application.Abstractions.Read;
using BookingHub.Application.Common.Caching;
using BookingHub.Application.Dtos;
using BookingHub.Application.Features.Hotels.AddRoomType;
using BookingHub.Application.Features.Hotels.ChangeRoomTypePrice;
using BookingHub.Application.Features.Hotels.CreateHotel;
using BookingHub.Application.Features.Hotels.DeleteHotel;
using BookingHub.Application.Features.Hotels.GetAllHotels;
using BookingHub.Application.Features.Hotels.GetHotelById;
using BookingHub.Application.Features.Hotels.GetRoomTypes;
using BookingHub.Application.Features.Hotels.SearchHotels;
using BookingHub.Application.Features.Hotels.UpdateHotel;
using BookingHub.Domain.Entities;
using BookingHub.Domain.Identifiers;
using BookingHub.Domain.Primitives;
using BookingHub.Domain.ValueObjects;
using FluentValidation.Results;
using Shouldly;

namespace BookingHub.UnitTests.Application;

public sealed class HotelCommandsTests
{
    private static readonly DateTimeOffset FixedNow = new(2027, 1, 10, 12, 0, 0, TimeSpan.Zero);

    // -------------------------------------------------------------------------
    // CreateHotelCommandHandler
    // -------------------------------------------------------------------------

    [Fact]
    public async Task CreateHotel_CreatesTrimsAndSavesHotel_WhenCommandIsValid()
    {
        FakeHotelRepository repo = new();
        FakeUnitOfWork uow = new();
        CreateHotelCommandHandler handler = new(repo, uow, new FixedTimeProvider(FixedNow));

        Result<Guid> result = await handler.Handle(
            new CreateHotelCommand("  Nile Grand  ", "  Cairo ", " 10 Corniche Rd ", 5, "  Riverside hotel  "),
            CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        repo.AddedHotels.Count.ShouldBe(1);
        Hotel added = repo.AddedHotels[0];
        result.Value.ShouldBe(added.Id.Value);
        added.Name.ShouldBe("Nile Grand");
        added.Address.City.ShouldBe("Cairo");
        added.Address.Street.ShouldBe("10 Corniche Rd");
        added.Stars.ShouldBe(5);
        added.Description.ShouldBe("Riverside hotel");
        uow.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task CreateHotel_ReturnsValidationError_WhenAddressIsBlank()
    {
        FakeHotelRepository repo = new();
        FakeUnitOfWork uow = new();
        CreateHotelCommandHandler handler = new(repo, uow, new FixedTimeProvider(FixedNow));

        Result<Guid> result = await handler.Handle(
            new CreateHotelCommand("Nile Grand", "Cairo", "   ", 5, null),
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Type.ShouldBe(ErrorType.Validation);
        repo.AddedHotels.ShouldBeEmpty();
        uow.SaveCount.ShouldBe(0);
    }

    // -------------------------------------------------------------------------
    // UpdateHotelCommandHandler
    // -------------------------------------------------------------------------

    [Fact]
    public async Task UpdateHotel_UpdatesDetailsSavesAndInvalidatesCache_WhenHotelExists()
    {
        Hotel hotel = BuildHotel();
        FakeHotelRepository repo = new() { Hotel = hotel };
        FakeUnitOfWork uow = new();
        FakeCacheInvalidator cacheInvalidator = new();
        UpdateHotelCommandHandler handler = new(repo, uow, cacheInvalidator);

        Result<Guid> result = await handler.Handle(
            new UpdateHotelCommand(hotel.Id.Value, "Renovated Palace", "Alexandria", "42 Seafront Ave", 4, "Updated"),
            CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(hotel.Id.Value);
        hotel.Name.ShouldBe("Renovated Palace");
        hotel.Address.City.ShouldBe("Alexandria");
        hotel.Address.Street.ShouldBe("42 Seafront Ave");
        hotel.Stars.ShouldBe(4);
        uow.SaveCount.ShouldBe(1);
        cacheInvalidator.RemovedKeys.ShouldBe([HotelCacheKeys.For(hotel.Id.Value)]);
    }

    [Fact]
    public async Task UpdateHotel_ReturnsNotFoundAndDoesNotInvalidateCache_WhenHotelDoesNotExist()
    {
        FakeHotelRepository repo = new();
        FakeUnitOfWork uow = new();
        FakeCacheInvalidator cacheInvalidator = new();
        UpdateHotelCommandHandler handler = new(repo, uow, cacheInvalidator);

        Result<Guid> result = await handler.Handle(
            new UpdateHotelCommand(Guid.NewGuid(), "Ghost", "Cairo", "1 Main St", 3, null),
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Type.ShouldBe(ErrorType.NotFound);
        result.Error.Code.ShouldBe("Hotel.NotFound");
        uow.SaveCount.ShouldBe(0);
        cacheInvalidator.RemovedKeys.ShouldBeEmpty();
    }

    // -------------------------------------------------------------------------
    // DeleteHotelCommandHandler
    // -------------------------------------------------------------------------

    [Fact]
    public async Task DeleteHotel_ReturnsNotFound_WhenHotelDoesNotExist()
    {
        FakeHotelRepository repo = new();
        FakeUnitOfWork uow = new();
        FakeCacheInvalidator cacheInvalidator = new();
        DeleteHotelCommandHandler handler = new(repo, uow, cacheInvalidator);

        Result result = await handler.Handle(new DeleteHotelCommand(Guid.NewGuid()), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Type.ShouldBe(ErrorType.NotFound);
        cacheInvalidator.RemovedKeys.ShouldBeEmpty();
    }

    [Fact]
    public async Task DeleteHotel_ReturnsConflictAndDoesNotRemoveOrInvalidate_WhenBookingsExist()
    {
        Hotel hotel = BuildHotel();
        FakeHotelRepository repo = new() { HotelForUpdate = hotel, HasBookings = true };
        FakeUnitOfWork uow = new();
        FakeCacheInvalidator cacheInvalidator = new();
        DeleteHotelCommandHandler handler = new(repo, uow, cacheInvalidator);

        Result result = await handler.Handle(new DeleteHotelCommand(hotel.Id.Value), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Type.ShouldBe(ErrorType.Conflict);
        result.Error.Code.ShouldBe("Hotel.HasBookings");
        repo.RemovedHotels.ShouldBeEmpty();
        uow.SaveCount.ShouldBe(0);
        cacheInvalidator.RemovedKeys.ShouldBeEmpty();
    }

    [Fact]
    public async Task DeleteHotel_MapsForeignKeyViolation_ToHasBookingsConflict()
    {
        Hotel hotel = BuildHotel();
        FakeHotelRepository repo = new() { HotelForUpdate = hotel, HasBookings = false };
        FakeUnitOfWork uow = new()
        {
            SaveException = new PersistenceConflictException(
                PersistenceConflictKind.ForeignKeyViolation,
                "FK violation",
                new Exception("23503"))
        };
        FakeCacheInvalidator cacheInvalidator = new();
        DeleteHotelCommandHandler handler = new(repo, uow, cacheInvalidator);

        Result result = await handler.Handle(new DeleteHotelCommand(hotel.Id.Value), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Type.ShouldBe(ErrorType.Conflict);
        result.Error.Code.ShouldBe("Hotel.HasBookings");
        cacheInvalidator.RemovedKeys.ShouldBeEmpty();
    }

    [Fact]
    public async Task DeleteHotel_RemovesSavesAndInvalidatesCache_WhenNoBookingsExist()
    {
        Hotel hotel = BuildHotel();
        FakeHotelRepository repo = new() { HotelForUpdate = hotel, HasBookings = false };
        FakeUnitOfWork uow = new();
        FakeCacheInvalidator cacheInvalidator = new();
        DeleteHotelCommandHandler handler = new(repo, uow, cacheInvalidator);

        Result result = await handler.Handle(new DeleteHotelCommand(hotel.Id.Value), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        repo.RemovedHotels.ShouldBe([hotel]);
        uow.SaveCount.ShouldBe(1);
        cacheInvalidator.RemovedKeys.ShouldBe([HotelCacheKeys.For(hotel.Id.Value)]);
    }

    // -------------------------------------------------------------------------
    // AddRoomTypeCommandHandler
    // -------------------------------------------------------------------------

    [Fact]
    public async Task AddRoomType_AddsSavesAndInvalidatesCache_WhenUnique()
    {
        Hotel hotel = BuildHotel();
        FakeHotelRepository repo = new() { HotelForUpdate = hotel };
        FakeUnitOfWork uow = new();
        FakeCacheInvalidator cacheInvalidator = new();
        AddRoomTypeCommandHandler handler = new(repo, uow, cacheInvalidator, new FixedTimeProvider(FixedNow));

        Result<Guid> result = await handler.Handle(
            new AddRoomTypeCommand(hotel.Id.Value, "Deluxe", 2, 180m, 4),
            CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        repo.AddedRoomTypes.Count.ShouldBe(1);
        RoomType added = repo.AddedRoomTypes[0];
        result.Value.ShouldBe(added.Id.Value);
        added.Name.ShouldBe("Deluxe");
        added.PricePerNight.Amount.ShouldBe(180m);
        uow.SaveCount.ShouldBe(1);
        cacheInvalidator.RemovedKeys.ShouldBe([HotelCacheKeys.For(hotel.Id.Value)]);
    }

    [Fact]
    public async Task AddRoomType_ReturnsConflict_WhenDuplicateNameExistsInAggregate()
    {
        Hotel hotel = BuildHotel();
        hotel.AddRoomType("Deluxe", 2, Money.Of(180m), 4, nowUtc: FixedNow).IsSuccess.ShouldBeTrue();

        FakeHotelRepository repo = new() { HotelForUpdate = hotel };
        FakeUnitOfWork uow = new();
        FakeCacheInvalidator cacheInvalidator = new();
        AddRoomTypeCommandHandler handler = new(repo, uow, cacheInvalidator, new FixedTimeProvider(FixedNow));

        Result<Guid> result = await handler.Handle(
            new AddRoomTypeCommand(hotel.Id.Value, "deluxe", 2, 200m, 2),
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Type.ShouldBe(ErrorType.Conflict);
        result.Error.Title.ShouldBe("Duplicate room type");
        repo.AddedRoomTypes.ShouldBeEmpty();
        uow.SaveCount.ShouldBe(0);
        cacheInvalidator.RemovedKeys.ShouldBeEmpty();
    }

    [Fact]
    public async Task AddRoomType_MapsUniqueViolation_ToDuplicateRoomTypeConflict()
    {
        Hotel hotel = BuildHotel();
        FakeHotelRepository repo = new() { HotelForUpdate = hotel };
        FakeUnitOfWork uow = new()
        {
            SaveException = new PersistenceConflictException(
                PersistenceConflictKind.UniqueViolation,
                "Unique violation",
                new Exception("23505"))
        };
        FakeCacheInvalidator cacheInvalidator = new();
        AddRoomTypeCommandHandler handler = new(repo, uow, cacheInvalidator, new FixedTimeProvider(FixedNow));

        Result<Guid> result = await handler.Handle(
            new AddRoomTypeCommand(hotel.Id.Value, "Suite", 4, 350m, 2),
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Type.ShouldBe(ErrorType.Conflict);
        result.Error.Code.ShouldBe("Hotel.DuplicateRoomType");
        cacheInvalidator.RemovedKeys.ShouldBeEmpty();
    }

    // -------------------------------------------------------------------------
    // ChangeRoomTypePriceCommandHandler
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ChangeRoomTypePrice_UpdatesPriceSavesAndInvalidatesCache_WhenRoomTypeExists()
    {
        Hotel hotel = BuildHotel();
        RoomType roomType = hotel.AddRoomType("Suite", 4, Money.Of(250m), 2, nowUtc: FixedNow).Value!;

        FakeHotelRepository repo = new() { HotelWithRoomTypes = hotel };
        FakeUnitOfWork uow = new();
        FakeCacheInvalidator cacheInvalidator = new();
        ChangeRoomTypePriceCommandHandler handler = new(repo, uow, cacheInvalidator, new FixedTimeProvider(FixedNow));

        Result<Guid> result = await handler.Handle(
            new ChangeRoomTypePriceCommand(hotel.Id.Value, roomType.Id.Value, 325.50m),
            CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(roomType.Id.Value);
        roomType.PricePerNight.Amount.ShouldBe(325.50m);
        uow.SaveCount.ShouldBe(1);
        cacheInvalidator.RemovedKeys.ShouldBe([HotelCacheKeys.For(hotel.Id.Value)]);
    }

    [Fact]
    public async Task ChangeRoomTypePrice_ReturnsNotFound_WhenRoomTypeDoesNotExistInHotel()
    {
        Hotel hotel = BuildHotel();
        FakeHotelRepository repo = new() { HotelWithRoomTypes = hotel };
        FakeUnitOfWork uow = new();
        FakeCacheInvalidator cacheInvalidator = new();
        ChangeRoomTypePriceCommandHandler handler = new(repo, uow, cacheInvalidator, new FixedTimeProvider(FixedNow));

        Result<Guid> result = await handler.Handle(
            new ChangeRoomTypePriceCommand(hotel.Id.Value, Guid.NewGuid(), 199m),
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Type.ShouldBe(ErrorType.NotFound);
        result.Error.Code.ShouldBe("RoomType.NotFound");
        uow.SaveCount.ShouldBe(0);
        cacheInvalidator.RemovedKeys.ShouldBeEmpty();
    }

    // -------------------------------------------------------------------------
    // Hotel Query Handlers
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GetHotelById_ReturnsNotFoundWhenMissing_AndReturnsDtoWhenFound()
    {
        Guid hotelId = Guid.CreateVersion7();
        HotelResponse dto = new(hotelId, "Nile Grand", "Cairo", "10 Corniche Rd", 5, "Luxury");

        GetHotelByIdQueryHandler missingHandler = new(new FakeHotelReadRepository());
        Result<HotelResponse> missing = await missingHandler.Handle(new GetHotelByIdQuery(hotelId), CancellationToken.None);
        missing.IsFailure.ShouldBeTrue();
        missing.Error!.Type.ShouldBe(ErrorType.NotFound);

        GetHotelByIdQueryHandler foundHandler = new(new FakeHotelReadRepository { Hotel = dto });
        Result<HotelResponse> found = await foundHandler.Handle(new GetHotelByIdQuery(hotelId), CancellationToken.None);
        found.IsSuccess.ShouldBeTrue();
        found.Value.ShouldBe(dto);
    }

    [Fact]
    public async Task GetAllHotels_AndGetRoomTypes_AndSearchHotels_DelegateToReadRepository()
    {
        HotelResponse dto = new(Guid.CreateVersion7(), "Nile Grand", "Cairo", "10 Corniche Rd", 5, null);
        RoomTypeResponse rt = new(Guid.CreateVersion7(), dto.Id, "Double", 2, 150m, 3, "USD");
        FakeHotelReadRepository readRepo = new()
        {
            Hotels = [dto],
            RoomTypes = [rt]
        };

        Result<IReadOnlyList<HotelResponse>> all = await new GetAllHotelsQueryHandler(readRepo)
            .Handle(new GetAllHotelsQuery(), CancellationToken.None);
        all.IsSuccess.ShouldBeTrue();
        all.Value!.Count.ShouldBe(1);

        Result<IReadOnlyList<RoomTypeResponse>> roomTypes = await new GetRoomTypesQueryHandler(readRepo)
            .Handle(new GetRoomTypesQuery(dto.Id), CancellationToken.None);
        roomTypes.IsSuccess.ShouldBeTrue();
        roomTypes.Value!.Single().Id.ShouldBe(rt.Id);

        Result<PagedResponse<HotelSearchItemResponse>> invalidDates = await new SearchHotelsQueryHandler(readRepo)
            .Handle(
                new SearchHotelsQuery("Cairo", new DateOnly(2027, 3, 15), new DateOnly(2027, 3, 15), 2, 1, 10),
                CancellationToken.None);
        invalidDates.IsSuccess.ShouldBeTrue();
        invalidDates.Value!.Items.ShouldBeEmpty();
    }

    // -------------------------------------------------------------------------
    // Hotel / Search / RoomType Validators
    // -------------------------------------------------------------------------

    [Fact]
    public void CreateHotelCommandValidator_ValidatesRequiredFieldsAndStarsRange()
    {
        CreateHotelCommandValidator validator = new();

        ValidationResult invalid = validator.Validate(new CreateHotelCommand(
            Name: string.Empty,
            City: string.Empty,
            Address: string.Empty,
            Stars: 6,
            Description: new string('a', 2001)));

        invalid.IsValid.ShouldBeFalse();
        invalid.Errors.ShouldContain(e => e.PropertyName == nameof(CreateHotelCommand.Name));
        invalid.Errors.ShouldContain(e => e.PropertyName == nameof(CreateHotelCommand.City));
        invalid.Errors.ShouldContain(e => e.PropertyName == nameof(CreateHotelCommand.Address));
        invalid.Errors.ShouldContain(e => e.PropertyName == nameof(CreateHotelCommand.Stars));
        invalid.Errors.ShouldContain(e => e.PropertyName == nameof(CreateHotelCommand.Description));

        ValidationResult valid = validator.Validate(new CreateHotelCommand(
            "Nile Grand",
            "Cairo",
            "10 Corniche Rd",
            5,
            "Luxury hotel"));
        valid.IsValid.ShouldBeTrue();
    }

    [Fact]
    public void UpdateHotelCommandValidator_FailsForEmptyHotelIdAndInvalidStars()
    {
        UpdateHotelCommandValidator validator = new();

        ValidationResult invalid = validator.Validate(new UpdateHotelCommand(
            Guid.Empty,
            "Nile Grand",
            "Cairo",
            "10 Corniche Rd",
            0,
            null));

        invalid.IsValid.ShouldBeFalse();
        invalid.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateHotelCommand.HotelId));
        invalid.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateHotelCommand.Stars));
    }

    [Fact]
    public void AddRoomTypeCommandValidator_AcceptsMinimumPriceOfOneCent_AndRejectsOutOfBoundsValues()
    {
        AddRoomTypeCommandValidator validator = new();

        ValidationResult valid = validator.Validate(new AddRoomTypeCommand(Guid.NewGuid(), "Budget Bed", 1, 0.01m, 1));
        valid.IsValid.ShouldBeTrue();

        ValidationResult invalid = validator.Validate(new AddRoomTypeCommand(Guid.Empty, string.Empty, 0, 0m, 0));
        invalid.IsValid.ShouldBeFalse();
        invalid.Errors.ShouldContain(e => e.PropertyName == nameof(AddRoomTypeCommand.HotelId));
        invalid.Errors.ShouldContain(e => e.PropertyName == nameof(AddRoomTypeCommand.Name));
        invalid.Errors.ShouldContain(e => e.PropertyName == nameof(AddRoomTypeCommand.Capacity));
        invalid.Errors.ShouldContain(e => e.PropertyName == nameof(AddRoomTypeCommand.PricePerNight));
        invalid.Errors.ShouldContain(e => e.PropertyName == nameof(AddRoomTypeCommand.Count));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(1_000_000.01)]
    public void ChangeRoomTypePriceCommandValidator_Fails_WhenPriceOutOfRange(decimal price)
    {
        ChangeRoomTypePriceCommandValidator validator = new();

        ValidationResult result = validator.Validate(
            new ChangeRoomTypePriceCommand(Guid.NewGuid(), Guid.NewGuid(), price));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(ChangeRoomTypePriceCommand.PricePerNight));
    }

    [Theory]
    [InlineData(0.01)]
    [InlineData(250.00)]
    [InlineData(1_000_000.00)]
    public void ChangeRoomTypePriceCommandValidator_Succeeds_WhenPriceWithinRange(decimal price)
    {
        ChangeRoomTypePriceCommandValidator validator = new();

        ValidationResult result = validator.Validate(
            new ChangeRoomTypePriceCommand(Guid.NewGuid(), Guid.NewGuid(), price));

        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public void GetHotelByIdAndGetRoomTypesValidators_RejectEmptyGuids()
    {
        GetHotelByIdQueryValidator hotelValidator = new();
        hotelValidator.Validate(new GetHotelByIdQuery(Guid.Empty)).IsValid.ShouldBeFalse();
        hotelValidator.Validate(new GetHotelByIdQuery(Guid.NewGuid())).IsValid.ShouldBeTrue();

        GetRoomTypesQueryValidator roomTypesValidator = new();
        roomTypesValidator.Validate(new GetRoomTypesQuery(Guid.Empty)).IsValid.ShouldBeFalse();
        roomTypesValidator.Validate(new GetRoomTypesQuery(Guid.NewGuid())).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void SearchHotelsQueryValidator_ValidatesDatePairingPastCheckInAndPagingBounds()
    {
        SearchHotelsQueryValidator validator = new(new FixedTimeProvider(FixedNow));

        ValidationResult oneDateOnly = validator.Validate(new SearchHotelsQuery(
            City: "Cairo",
            CheckIn: new DateOnly(2027, 1, 12),
            CheckOut: null,
            Guests: 2,
            Page: 1,
            PageSize: 10));
        oneDateOnly.IsValid.ShouldBeFalse();
        oneDateOnly.Errors.ShouldContain(e => e.PropertyName == nameof(SearchHotelsQuery.CheckIn));

        ValidationResult pastCheckIn = validator.Validate(new SearchHotelsQuery(
            City: "Cairo",
            CheckIn: new DateOnly(2027, 1, 9),
            CheckOut: new DateOnly(2027, 1, 12),
            Guests: 2,
            Page: 1,
            PageSize: 10));
        pastCheckIn.IsValid.ShouldBeFalse();
        pastCheckIn.Errors.ShouldContain(e => e.PropertyName == nameof(SearchHotelsQuery.CheckIn));

        ValidationResult badBounds = validator.Validate(new SearchHotelsQuery(
            City: "Cairo",
            CheckIn: new DateOnly(2027, 1, 12),
            CheckOut: new DateOnly(2027, 1, 12),
            Guests: 25,
            Page: 0,
            PageSize: 101));
        badBounds.IsValid.ShouldBeFalse();
        badBounds.Errors.ShouldContain(e => e.PropertyName == nameof(SearchHotelsQuery.CheckOut));
        badBounds.Errors.ShouldContain(e => e.PropertyName == nameof(SearchHotelsQuery.Guests));
        badBounds.Errors.ShouldContain(e => e.PropertyName == nameof(SearchHotelsQuery.Page));
        badBounds.Errors.ShouldContain(e => e.PropertyName == nameof(SearchHotelsQuery.PageSize));

        ValidationResult valid = validator.Validate(new SearchHotelsQuery(
            City: "Cairo",
            CheckIn: new DateOnly(2027, 1, 12),
            CheckOut: new DateOnly(2027, 1, 15),
            Guests: 2,
            Page: 1,
            PageSize: 20));
        valid.IsValid.ShouldBeTrue();
    }

    // -------------------------------------------------------------------------
    // Helpers & fakes
    // -------------------------------------------------------------------------

    private static Hotel BuildHotel(string name = "Cairo Palace") =>
        Hotel.Create(
            name,
            Address.Of("Cairo", "10 Nile Corniche"),
            5,
            nowUtc: FixedNow).Value!;

    private sealed class FakeCacheInvalidator : ICacheInvalidator
    {
        public List<string> RemovedKeys { get; } = [];

        public Task RemoveAsync(string key, CancellationToken cancellationToken = default)
        {
            RemovedKeys.Add(key);
            return Task.CompletedTask;
        }
    }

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

    private sealed class FakeHotelReadRepository : IHotelReadRepository
    {
        public IReadOnlyList<HotelResponse> Hotels { get; init; } = [];
        public HotelResponse? Hotel { get; init; }
        public IReadOnlyList<RoomTypeResponse>? RoomTypes { get; init; }
        public PagedResponse<HotelSearchItemResponse> SearchResponse { get; init; } =
            new([], 1, 10, 0, 0);

        public Task<IReadOnlyList<HotelResponse>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Hotels);

        public Task<HotelResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Hotel);

        public Task<PagedResponse<HotelSearchItemResponse>> SearchAsync(
            SearchHotelsRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(SearchResponse);

        public Task<IReadOnlyList<RoomTypeResponse>?> GetRoomTypesAsync(
            Guid hotelId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(RoomTypes);
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public Exception? SaveException { get; init; }
        public int SaveCount { get; private set; }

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
            Task.FromResult<IUnitOfWorkTransaction>(new NoOpTransaction());

        private sealed class NoOpTransaction : IUnitOfWorkTransaction
        {
            public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
            public Task RollbackAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
