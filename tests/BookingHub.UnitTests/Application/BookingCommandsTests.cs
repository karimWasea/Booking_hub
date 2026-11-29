using BookingHub.Application.Abstractions.Persistence;
using BookingHub.Application.Abstractions.Read;
using BookingHub.Application.Configuration;
using BookingHub.Application.Dtos;
using BookingHub.Application.Features.Bookings.CancelBooking;
using BookingHub.Application.Features.Bookings.CompleteBooking;
using BookingHub.Application.Features.Bookings.CreateBooking;
using BookingHub.Application.Features.Bookings.GetBookingById;
using BookingHub.Domain.Entities;
using BookingHub.Domain.Identifiers;
using BookingHub.Domain.Policies;
using BookingHub.Domain.Primitives;
using BookingHub.Domain.ValueObjects;
using FluentValidation.Results;
using Microsoft.Extensions.Options;
using Shouldly;

namespace BookingHub.UnitTests.Application;

public sealed class BookingCommandsTests
{
    private static readonly DateTimeOffset FixedNow = new(2027, 1, 10, 12, 0, 0, TimeSpan.Zero);

    // -------------------------------------------------------------------------
    // CreateBookingCommandHandler
    // -------------------------------------------------------------------------

    [Fact]
    public async Task CreateBooking_ReturnsValidationError_WhenCheckOutIsNotAfterCheckIn()
    {
        FakeUnitOfWork uow = new();
        CreateBookingCommandHandler handler = CreateBookingHandler(new FakeBookingRepository(), new FakeRoomInventoryRepository(), uow);

        CreateBookingCommand command = new(
            Guid.NewGuid(),
            "Karim Naser",
            "karim@example.com",
            new DateOnly(2027, 2, 10),
            new DateOnly(2027, 2, 10),
            1);

        Result<Guid> result = await handler.Handle(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Type.ShouldBe(ErrorType.Validation);
        result.Error.ValidationErrors!.ShouldContainKey(nameof(CreateBookingCommand.CheckOut));
        uow.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task CreateBooking_ReturnsValidationError_WhenGuestEmailIsInvalid()
    {
        FakeUnitOfWork uow = new();
        CreateBookingCommandHandler handler = CreateBookingHandler(new FakeBookingRepository(), new FakeRoomInventoryRepository(), uow);

        CreateBookingCommand command = new(
            Guid.NewGuid(),
            "Karim Naser",
            "not-an-email",
            new DateOnly(2027, 2, 1),
            new DateOnly(2027, 2, 3),
            1);

        Result<Guid> result = await handler.Handle(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Type.ShouldBe(ErrorType.Validation);
        result.Error.Code.ShouldBe("Email.InvalidFormat");
        uow.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task CreateBooking_ReturnsNotFound_WhenRoomTypeDoesNotExist()
    {
        FakeUnitOfWork uow = new();
        CreateBookingCommandHandler handler = CreateBookingHandler(new FakeBookingRepository(), new FakeRoomInventoryRepository(), uow);

        CreateBookingCommand command = new(
            Guid.NewGuid(),
            "Karim Naser",
            "karim@example.com",
            new DateOnly(2027, 2, 1),
            new DateOnly(2027, 2, 3),
            1);

        Result<Guid> result = await handler.Handle(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Type.ShouldBe(ErrorType.NotFound);
        result.Error.Code.ShouldBe("RoomType.NotFound");
        uow.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task CreateBooking_ReturnsValidationError_WhenGuestsExceedCapacity()
    {
        RoomType roomType = BuildRoomType(capacity: 2, count: 3, pricePerNight: 150m);
        FakeBookingRepository repo = new() { RoomType = roomType };
        FakeUnitOfWork uow = new();
        CreateBookingCommandHandler handler = CreateBookingHandler(repo, new FakeRoomInventoryRepository(), uow);

        CreateBookingCommand command = new(
            roomType.Id.Value,
            "Karim Naser",
            "karim@example.com",
            new DateOnly(2027, 2, 1),
            new DateOnly(2027, 2, 3),
            Guests: 3);

        Result<Guid> result = await handler.Handle(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Type.ShouldBe(ErrorType.Validation);
        result.Error.ValidationErrors!.ShouldContainKey(nameof(CreateBookingCommand.Guests));
        uow.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task CreateBooking_ReturnsValidationError_WhenStayExceedsMaxNights()
    {
        RoomType roomType = BuildRoomType(capacity: 2, count: 2, pricePerNight: 100m);
        FakeBookingRepository repo = new() { RoomType = roomType };
        FakeUnitOfWork uow = new();
        CreateBookingCommandHandler handler = CreateBookingHandler(repo, new FakeRoomInventoryRepository(), uow, maxNights: 7);

        CreateBookingCommand command = new(
            roomType.Id.Value,
            "Karim Naser",
            "karim@example.com",
            new DateOnly(2027, 2, 1),
            new DateOnly(2027, 2, 10),
            Guests: 1);

        Result<Guid> result = await handler.Handle(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Type.ShouldBe(ErrorType.Validation);
        result.Error.ValidationErrors!.ShouldContainKey(nameof(CreateBookingCommand.CheckOut));
        result.Error.Message.ShouldContain("7 night(s)");
        uow.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task CreateBooking_ReturnsConflict_WhenRoomTypeIsOverbookedOnAnyNight()
    {
        RoomType roomType = BuildRoomType(capacity: 2, count: 1, pricePerNight: 150m);
        RoomInventory soldOutNight = RoomInventory.Create(roomType.Id, new DateOnly(2027, 2, 2), 1).Value!;
        soldOutNight.Reserve(1).IsSuccess.ShouldBeTrue();

        FakeBookingRepository repo = new() { RoomType = roomType };
        FakeRoomInventoryRepository inventoryRepo = new() { Existing = [soldOutNight] };
        FakeUnitOfWork uow = new();
        CreateBookingCommandHandler handler = CreateBookingHandler(repo, inventoryRepo, uow);

        CreateBookingCommand command = new(
            roomType.Id.Value,
            "Karim Naser",
            "karim@example.com",
            new DateOnly(2027, 2, 1),
            new DateOnly(2027, 2, 4),
            Guests: 2);

        Result<Guid> result = await handler.Handle(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Type.ShouldBe(ErrorType.Conflict);
        result.Error.Code.ShouldBe("Inventory.NoAvailability");
        result.Error.Title.ShouldBe("No rooms available");
        repo.AddedBookings.ShouldBeEmpty();
        uow.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task CreateBooking_ReservesInventoriesAppliesWeekendPricingConfirmsAndSaves_WhenAvailable()
    {
        // 2027-02-04 (Thu = 100), 2027-02-05 (Fri +20% = 120), 2027-02-06 (Sat +20% = 120) -> 340
        RoomType roomType = BuildRoomType(capacity: 2, count: 2, pricePerNight: 100m);
        RoomInventory existingThu = RoomInventory.Create(roomType.Id, new DateOnly(2027, 2, 4), 2).Value!;
        existingThu.Reserve(1).IsSuccess.ShouldBeTrue();

        FakeBookingRepository repo = new() { RoomType = roomType };
        FakeRoomInventoryRepository inventoryRepo = new() { Existing = [existingThu] };
        FakeUnitOfWork uow = new();
        CreateBookingCommandHandler handler = CreateBookingHandler(repo, inventoryRepo, uow);

        CreateBookingCommand command = new(
            roomType.Id.Value,
            "  Karim Naser  ",
            "  karim@example.com  ",
            new DateOnly(2027, 2, 4),
            new DateOnly(2027, 2, 7),
            Guests: 2);

        Result<Guid> result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        repo.AddedBookings.Count.ShouldBe(1);
        Booking savedBooking = repo.AddedBookings[0];
        result.Value.ShouldBe(savedBooking.Id.Value);
        savedBooking.GuestName.ShouldBe("Karim Naser");
        savedBooking.GuestEmail.Value.ShouldBe("karim@example.com");
        savedBooking.Stay.Nights.ShouldBe(3);
        savedBooking.TotalPrice.Amount.ShouldBe(340m);
        savedBooking.TotalPrice.Currency.ShouldBe("USD");
        savedBooking.Status.ShouldBe(BookingStatus.Confirmed);
        savedBooking.CreatedAtUtc.ShouldBe(FixedNow);
        savedBooking.ConfirmedAtUtc.ShouldBe(FixedNow);

        existingThu.ReservedCount.ShouldBe(2);
        inventoryRepo.AddedInventories.Count.ShouldBe(2);
        inventoryRepo.AddedInventories.ShouldAllBe(inv => inv.ReservedCount == 1 && inv.TotalCount == 2);
        uow.SaveCount.ShouldBe(1);
    }

    [Theory]
    [InlineData(PersistenceConflictKind.ConcurrencyConflict)]
    [InlineData(PersistenceConflictKind.UniqueViolation)]
    public async Task CreateBooking_MapsPersistenceConflict_ToNoAvailabilityConflict(PersistenceConflictKind conflictKind)
    {
        RoomType roomType = BuildRoomType(capacity: 2, count: 1, pricePerNight: 120m);
        FakeBookingRepository repo = new() { RoomType = roomType };
        FakeRoomInventoryRepository inventoryRepo = new();
        FakeUnitOfWork uow = new()
        {
            SaveException = new PersistenceConflictException(
                conflictKind,
                "Concurrent inventory update",
                new Exception("concurrency"))
        };
        CreateBookingCommandHandler handler = CreateBookingHandler(repo, inventoryRepo, uow);

        CreateBookingCommand command = new(
            roomType.Id.Value,
            "Karim Naser",
            "karim@example.com",
            new DateOnly(2027, 2, 1),
            new DateOnly(2027, 2, 3),
            Guests: 1);

        Result<Guid> result = await handler.Handle(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Type.ShouldBe(ErrorType.Conflict);
        result.Error.Code.ShouldBe("Inventory.NoAvailability");
        result.Error.Title.ShouldBe("No rooms available");
    }

    // -------------------------------------------------------------------------
    // CancelBookingCommandHandler
    // -------------------------------------------------------------------------

    [Fact]
    public async Task CancelBooking_ReturnsNotFound_WhenBookingDoesNotExist()
    {
        FakeUnitOfWork uow = new();
        CancelBookingCommandHandler handler = CreateCancelHandler(new FakeBookingRepository(), new FakeRoomInventoryRepository(), uow);

        Result<Guid> result = await handler.Handle(new CancelBookingCommand(Guid.NewGuid()), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Type.ShouldBe(ErrorType.NotFound);
        result.Error.Code.ShouldBe("Booking.NotFound");
        uow.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task CancelBooking_ReturnsConflict_WhenBookingIsAlreadyCancelled()
    {
        RoomType roomType = BuildRoomType(capacity: 2, count: 2, pricePerNight: 100m);
        Booking booking = BuildBooking(roomType, checkIn: new DateOnly(2027, 1, 20), confirm: true);
        booking.Cancel(FixedNow.AddDays(-1), new StandardCancellationPolicy(48, 24)).IsSuccess.ShouldBeTrue();

        FakeBookingRepository repo = new() { Booking = booking };
        FakeUnitOfWork uow = new();
        CancelBookingCommandHandler handler = CreateCancelHandler(repo, new FakeRoomInventoryRepository(), uow);

        Result<Guid> result = await handler.Handle(new CancelBookingCommand(booking.Id.Value), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Type.ShouldBe(ErrorType.Conflict);
        result.Error.Title.ShouldBe("Booking already cancelled");
        uow.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task CancelBooking_ReturnsConflict_WhenCancellationWindowIsClosed()
    {
        RoomType roomType = BuildRoomType(capacity: 2, count: 2, pricePerNight: 100m);
        Booking booking = BuildBooking(roomType, checkIn: new DateOnly(2027, 1, 10), confirm: true);

        FakeBookingRepository repo = new() { Booking = booking };
        FakeUnitOfWork uow = new();
        CancelBookingCommandHandler handler = CreateCancelHandler(
            repo,
            new FakeRoomInventoryRepository(),
            uow,
            freeCancellationHours: 48,
            cancellationHours: 24);

        Result<Guid> result = await handler.Handle(new CancelBookingCommand(booking.Id.Value), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Type.ShouldBe(ErrorType.Conflict);
        result.Error.Title.ShouldBe("Cancellation window closed");
        uow.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task CancelBooking_CancelsFreeReleasesInventoryAndSaves_WhenBeforeFreeWindow()
    {
        RoomType roomType = BuildRoomType(capacity: 2, count: 2, pricePerNight: 100m);
        DateOnly checkIn = new(2027, 1, 20);
        Booking booking = BuildBooking(roomType, checkIn: checkIn, confirm: true);

        RoomInventory night1 = RoomInventory.Create(roomType.Id, checkIn, 2).Value!;
        RoomInventory night2 = RoomInventory.Create(roomType.Id, checkIn.AddDays(1), 2).Value!;
        night1.Reserve(1).IsSuccess.ShouldBeTrue();
        night2.Reserve(1).IsSuccess.ShouldBeTrue();

        FakeBookingRepository repo = new() { Booking = booking };
        FakeRoomInventoryRepository inventoryRepo = new() { Existing = [night1, night2] };
        FakeUnitOfWork uow = new();
        CancelBookingCommandHandler handler = CreateCancelHandler(repo, inventoryRepo, uow);

        Result<Guid> result = await handler.Handle(new CancelBookingCommand(booking.Id.Value), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(booking.Id.Value);
        booking.Status.ShouldBe(BookingStatus.Cancelled);
        booking.CancelledAtUtc.ShouldBe(FixedNow);
        booking.CancellationFee!.Amount.ShouldBe(0m);
        night1.ReservedCount.ShouldBe(0);
        night2.ReservedCount.ShouldBe(0);
        uow.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task CancelBooking_ChargesOneNightFeeAndReleasesInventory_WhenInsideLateWindow()
    {
        RoomType roomType = BuildRoomType(capacity: 2, count: 2, pricePerNight: 100m);
        // CheckIn = 2027-01-12; free deadline = 2027-01-10 00:00 UTC; FixedNow = 2027-01-10 12:00 UTC -> late fee window
        Booking booking = BuildBooking(roomType, checkIn: new DateOnly(2027, 1, 12), confirm: true);
        RoomInventory night1 = RoomInventory.Create(roomType.Id, new DateOnly(2027, 1, 12), 2).Value!;
        night1.Reserve(1).IsSuccess.ShouldBeTrue();

        FakeBookingRepository repo = new() { Booking = booking };
        FakeRoomInventoryRepository inventoryRepo = new() { Existing = [night1] };
        FakeUnitOfWork uow = new();
        CancelBookingCommandHandler handler = CreateCancelHandler(
            repo,
            inventoryRepo,
            uow,
            freeCancellationHours: 48,
            cancellationHours: 24);

        Result<Guid> result = await handler.Handle(new CancelBookingCommand(booking.Id.Value), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        booking.Status.ShouldBe(BookingStatus.Cancelled);
        booking.CancellationFee!.Amount.ShouldBe(100m);
        night1.ReservedCount.ShouldBe(0);
        uow.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task CancelBooking_MapsConcurrencyConflict_ToBookingConcurrencyConflict()
    {
        RoomType roomType = BuildRoomType(capacity: 2, count: 2, pricePerNight: 100m);
        Booking booking = BuildBooking(roomType, checkIn: new DateOnly(2027, 1, 20), confirm: true);

        FakeBookingRepository repo = new() { Booking = booking };
        FakeUnitOfWork uow = new()
        {
            SaveException = new PersistenceConflictException(
                PersistenceConflictKind.ConcurrencyConflict,
                "Row version mismatch",
                new Exception("xmin"))
        };
        CancelBookingCommandHandler handler = CreateCancelHandler(repo, new FakeRoomInventoryRepository(), uow);

        Result<Guid> result = await handler.Handle(new CancelBookingCommand(booking.Id.Value), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Type.ShouldBe(ErrorType.Conflict);
        result.Error.Code.ShouldBe("Booking.ConcurrencyConflict");
    }

    // -------------------------------------------------------------------------
    // CompleteBookingCommandHandler & GetBookingByIdQueryHandler
    // -------------------------------------------------------------------------

    [Fact]
    public async Task CompleteBooking_ReturnsNotFound_WhenBookingDoesNotExist()
    {
        FakeUnitOfWork uow = new();
        CompleteBookingCommandHandler handler = new(new FakeBookingRepository(), uow, new FixedTimeProvider(FixedNow));

        Result<Guid> result = await handler.Handle(new CompleteBookingCommand(Guid.NewGuid()), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Type.ShouldBe(ErrorType.NotFound);
        result.Error.Code.ShouldBe("Booking.NotFound");
        uow.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task CompleteBooking_TransitionsConfirmedBookingToCompletedAndSaves()
    {
        RoomType roomType = BuildRoomType(capacity: 2, count: 2, pricePerNight: 100m);
        Booking booking = BuildBooking(roomType, checkIn: new DateOnly(2027, 1, 1), confirm: true);
        FakeBookingRepository repo = new() { Booking = booking };
        FakeUnitOfWork uow = new();

        CompleteBookingCommandHandler handler = new(repo, uow, new FixedTimeProvider(FixedNow));
        Result<Guid> result = await handler.Handle(new CompleteBookingCommand(booking.Id.Value), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(booking.Id.Value);
        booking.Status.ShouldBe(BookingStatus.Completed);
        booking.CompletedAtUtc.ShouldBe(FixedNow);
        uow.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task CompleteBooking_ReturnsConflict_WhenBookingIsAlreadyCancelled()
    {
        RoomType roomType = BuildRoomType(capacity: 2, count: 2, pricePerNight: 100m);
        Booking booking = BuildBooking(roomType, checkIn: new DateOnly(2027, 1, 20), confirm: true);
        booking.Cancel(FixedNow.AddDays(-1), new StandardCancellationPolicy(48, 24)).IsSuccess.ShouldBeTrue();

        FakeBookingRepository repo = new() { Booking = booking };
        FakeUnitOfWork uow = new();
        CompleteBookingCommandHandler handler = new(repo, uow, new FixedTimeProvider(FixedNow));

        Result<Guid> result = await handler.Handle(new CompleteBookingCommand(booking.Id.Value), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Type.ShouldBe(ErrorType.Conflict);
        result.Error.Code.ShouldBe("Booking.InvalidTransition");
        uow.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task GetBookingById_ReturnsNotFound_WhenReadRepositoryReturnsNull()
    {
        GetBookingByIdQueryHandler handler = new(new FakeBookingReadRepository());

        Result<BookingResponse> result = await handler.Handle(
            new GetBookingByIdQuery(Guid.NewGuid()),
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Type.ShouldBe(ErrorType.NotFound);
        result.Error.Code.ShouldBe("Booking.NotFound");
    }

    [Fact]
    public async Task GetBookingById_ReturnsBookingResponse_WhenFound()
    {
        Guid bookingId = Guid.CreateVersion7();
        BookingResponse dto = new(
            bookingId,
            Guid.CreateVersion7(),
            "Nile Grand",
            Guid.CreateVersion7(),
            "Double",
            "Karim Naser",
            "karim@example.com",
            new DateOnly(2027, 2, 1),
            new DateOnly(2027, 2, 3),
            2,
            2,
            300m,
            BookingStatus.Confirmed,
            FixedNow,
            null,
            "USD",
            null,
            FixedNow,
            null);

        GetBookingByIdQueryHandler handler = new(new FakeBookingReadRepository { Booking = dto });

        Result<BookingResponse> result = await handler.Handle(
            new GetBookingByIdQuery(bookingId),
            CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(dto);
    }

    // -------------------------------------------------------------------------
    // Validators
    // -------------------------------------------------------------------------

    [Fact]
    public void CreateBookingCommandValidator_Fails_ForInvalidFields()
    {
        CreateBookingCommandValidator validator = new(new FixedTimeProvider(FixedNow));

        ValidationResult result = validator.Validate(new CreateBookingCommand(
            RoomTypeId: Guid.Empty,
            GuestName: string.Empty,
            GuestEmail: "not-an-email",
            CheckIn: new DateOnly(2027, 1, 9),
            CheckOut: new DateOnly(2027, 1, 9),
            Guests: 0));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateBookingCommand.RoomTypeId));
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateBookingCommand.GuestName));
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateBookingCommand.GuestEmail));
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateBookingCommand.CheckIn));
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateBookingCommand.CheckOut));
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateBookingCommand.Guests));
    }

    [Fact]
    public void CreateBookingCommandValidator_Passes_ForValidCommand()
    {
        CreateBookingCommandValidator validator = new(new FixedTimeProvider(FixedNow));

        ValidationResult result = validator.Validate(new CreateBookingCommand(
            RoomTypeId: Guid.NewGuid(),
            GuestName: "Karim Naser",
            GuestEmail: "karim@example.com",
            CheckIn: new DateOnly(2027, 1, 10),
            CheckOut: new DateOnly(2027, 1, 12),
            Guests: 2));

        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public void GetBookingByIdQueryValidator_FailsForEmptyGuid_AndPassesForValidGuid()
    {
        GetBookingByIdQueryValidator validator = new();

        ValidationResult invalid = validator.Validate(new GetBookingByIdQuery(Guid.Empty));
        invalid.IsValid.ShouldBeFalse();
        invalid.Errors.ShouldContain(e => e.PropertyName == nameof(GetBookingByIdQuery.BookingId));

        ValidationResult valid = validator.Validate(new GetBookingByIdQuery(Guid.NewGuid()));
        valid.IsValid.ShouldBeTrue();
    }

    // -------------------------------------------------------------------------
    // Helpers & fakes
    // -------------------------------------------------------------------------

    private static CreateBookingCommandHandler CreateBookingHandler(
        FakeBookingRepository repository,
        FakeRoomInventoryRepository inventoryRepository,
        FakeUnitOfWork unitOfWork,
        int maxNights = 30) =>
        new(
            repository,
            inventoryRepository,
            unitOfWork,
            new WeekendPricingPolicy(),
            Options.Create(new BookingOptions { MaxNights = maxNights }),
            new FixedTimeProvider(FixedNow));

    private static CancelBookingCommandHandler CreateCancelHandler(
        FakeBookingRepository repository,
        FakeRoomInventoryRepository inventoryRepository,
        FakeUnitOfWork unitOfWork,
        int freeCancellationHours = 48,
        int cancellationHours = 24) =>
        new(
            repository,
            inventoryRepository,
            unitOfWork,
            new StandardCancellationPolicy(freeCancellationHours, cancellationHours),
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

        return booking;
    }

    private sealed class FakeBookingRepository : IBookingRepository
    {
        public Booking? Booking { get; init; }
        public RoomType? RoomType { get; init; }
        public List<Booking> AddedBookings { get; } = [];

        public Task<Booking?> GetByIdNoTrackingAsync(BookingId id, CancellationToken cancellationToken) =>
            Task.FromResult(Booking);

        public Task<Booking?> GetByIdAsync(BookingId id, CancellationToken cancellationToken) =>
            Task.FromResult(Booking);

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

    private sealed class FakeBookingReadRepository : IBookingReadRepository
    {
        public BookingResponse? Booking { get; init; }

        public Task<BookingResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Booking);

        public Task<BookingNotificationData?> GetNotificationDataAsync(
            Guid id,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<BookingNotificationData?>(null);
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
