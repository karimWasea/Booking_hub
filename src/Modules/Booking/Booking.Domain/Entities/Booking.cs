using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.Modules.Booking.Domain.Events;
using BookingHub.Modules.Booking.Domain.Identifiers;
using BookingHub.Modules.Booking.Domain.Policies;
using BookingHub.Modules.Booking.Domain.ValueObjects;

namespace BookingHub.Modules.Booking.Domain.Entities;

public sealed class Booking : AggregateRoot<BookingId>, ITenantOwned
{
    public const int MaxGuestNameLength = 200;
    public const int MaxHotelNameLength = 200;
    public const int MaxHotelCityLength = 100;
    public const int MaxRoomTypeNameLength = 100;

    private Booking()
    {
    }

    private Booking(
        BookingId id,
        HotelRefId hotelId,
        string hotelName,
        string hotelCity,
        RoomTypeRefId roomTypeId,
        string roomTypeName,
        string guestName,
        Email guestEmail,
        DateRange stay,
        int guests,
        Money pricePerNight,
        Money totalPrice,
        DateTimeOffset createdAtUtc)
        : base(id)
    {
        HotelId = hotelId;
        HotelName = hotelName;
        HotelCity = hotelCity;
        RoomTypeId = roomTypeId;
        RoomTypeName = roomTypeName;
        GuestName = guestName;
        GuestEmail = guestEmail;
        Stay = stay;
        Guests = guests;
        PricePerNight = pricePerNight;
        TotalPrice = totalPrice;
        Status = BookingStatus.Pending;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid TenantId { get; private set; }

    public void AssignTenant(Guid tenantId)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("TenantId cannot be empty.", nameof(tenantId));
        }

        TenantId = tenantId;
    }

    public HotelRefId HotelId { get; private set; }

    public string HotelName { get; private set; } = string.Empty;

    public string HotelCity { get; private set; } = string.Empty;

    public RoomTypeRefId RoomTypeId { get; private set; }

    public string RoomTypeName { get; private set; } = string.Empty;

    public string GuestName { get; private set; } = string.Empty;

    public Email GuestEmail { get; private set; } = null!;

    public DateRange Stay { get; private set; } = null!;

    public int Guests { get; private set; }

    public Money PricePerNight { get; private set; } = null!;

    public Money TotalPrice { get; private set; } = null!;

    public Money? CancellationFee { get; private set; }

    public BookingStatus Status { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset? ConfirmedAtUtc { get; private set; }

    public DateTimeOffset? CancelledAtUtc { get; private set; }

    public DateTimeOffset? CompletedAtUtc { get; private set; }

    public static Result<Booking> Create(
        HotelRefId hotelId,
        string hotelName,
        string hotelCity,
        RoomTypeRefId roomTypeId,
        string roomTypeName,
        string guestName,
        Email guestEmail,
        DateRange stay,
        int guests,
        int roomCapacity,
        Money pricePerNight,
        IPricingPolicy pricingPolicy,
        int maxNights,
        DateTimeOffset nowUtc,
        BookingId? id = null)
    {
        ArgumentNullException.ThrowIfNull(pricingPolicy);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(roomCapacity);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxNights);

        if (id.HasValue && id.Value == BookingId.Empty)
        {
            return Result<Booking>.Failure(Error.Validation(
                "Booking.EmptyId",
                nameof(Id),
                "Booking ID cannot be empty."));
        }

        if (hotelId == HotelRefId.Empty)
        {
            return Result<Booking>.Failure(Error.Validation(
                "Booking.EmptyHotelId",
                nameof(HotelId),
                "Hotel ID is required."));
        }

        if (roomTypeId == RoomTypeRefId.Empty)
        {
            return Result<Booking>.Failure(Error.Validation(
                "Booking.EmptyRoomTypeId",
                nameof(RoomTypeId),
                "Room type ID is required."));
        }

        string normalizedHotelName = hotelName?.Trim() ?? string.Empty;
        string normalizedHotelCity = hotelCity?.Trim() ?? string.Empty;
        string normalizedRoomTypeName = roomTypeName?.Trim() ?? string.Empty;

        string normalizedGuestName = guestName?.Trim() ?? string.Empty;
        if (normalizedGuestName.Length == 0)
        {
            return Result<Booking>.Failure(Error.Validation(
                "Booking.EmptyGuestName",
                nameof(GuestName),
                "Guest name is required."));
        }

        if (normalizedGuestName.Length > MaxGuestNameLength)
        {
            return Result<Booking>.Failure(Error.Validation(
                "Booking.GuestNameTooLong",
                nameof(GuestName),
                $"Guest name cannot exceed {MaxGuestNameLength} characters."));
        }

        if (guestEmail is null)
        {
            return Result<Booking>.Failure(Error.Validation(
                "Booking.EmptyGuestEmail",
                nameof(GuestEmail),
                "Guest email is required."));
        }

        if (stay is null)
        {
            return Result<Booking>.Failure(Error.Validation(
                "Booking.MissingStay",
                nameof(Stay),
                "Stay date range is required."));
        }

        if (guests < 1)
        {
            return Result<Booking>.Failure(Error.Validation(
                "Booking.InvalidGuests",
                nameof(Guests),
                "At least 1 guest is required."));
        }

        if (guests > roomCapacity)
        {
            return Result<Booking>.Failure(Error.Validation(
                "Booking.CapacityExceeded",
                nameof(Guests),
                $"Room accommodates at most {roomCapacity} guest(s)."));
        }

        if (stay.Nights > maxNights)
        {
            return Result<Booking>.Failure(Error.Validation(
                "Booking.MaxNightsExceeded",
                "CheckOut",
                $"Bookings cannot exceed {maxNights} night(s)."));
        }

        if (pricePerNight is null || pricePerNight.Amount <= 0m)
        {
            return Result<Booking>.Failure(Error.Validation(
                "Booking.InvalidPrice",
                nameof(PricePerNight),
                "Price per night must be greater than zero."));
        }

        Money totalPrice = pricingPolicy.CalculateTotalPrice(pricePerNight, stay);
        BookingId bookingId = id ?? BookingId.New();

        Booking booking = new(
            bookingId,
            hotelId,
            normalizedHotelName,
            normalizedHotelCity,
            roomTypeId,
            normalizedRoomTypeName,
            normalizedGuestName,
            guestEmail,
            stay,
            guests,
            pricePerNight,
            totalPrice,
            nowUtc);

        booking.RaiseDomainEvent(new BookingCreatedDomainEvent(
            Guid.CreateVersion7(),
            nowUtc,
            booking.Id,
            booking.HotelId,
            booking.HotelName,
            booking.HotelCity,
            booking.RoomTypeId,
            booking.RoomTypeName,
            booking.GuestName,
            booking.GuestEmail,
            booking.Stay,
            booking.TotalPrice));

        return Result<Booking>.Success(booking);
    }

    public Result Confirm(DateTimeOffset nowUtc)
    {
        if (Status != BookingStatus.Pending)
        {
            return Result.Failure(Error.Conflict(
                "Booking.InvalidTransition",
                "Invalid booking transition",
                $"Booking '{Id}' cannot be confirmed from status '{Status}'."));
        }

        Status = BookingStatus.Confirmed;
        ConfirmedAtUtc = nowUtc;

        RaiseDomainEvent(new BookingConfirmedDomainEvent(
            Guid.CreateVersion7(),
            nowUtc,
            Id,
            HotelId,
            RoomTypeId));

        return Result.Success();
    }

    public Result Cancel(DateTimeOffset nowUtc, ICancellationPolicy cancellationPolicy)
    {
        ArgumentNullException.ThrowIfNull(cancellationPolicy);

        if (Status == BookingStatus.Cancelled)
        {
            return Result.Failure(Error.Conflict(
                "Booking.AlreadyCancelled",
                "Booking already cancelled",
                $"Booking '{Id}' has already been cancelled."));
        }

        if (Status == BookingStatus.Completed)
        {
            return Result.Failure(Error.Conflict(
                "Booking.AlreadyCompleted",
                "Booking already completed",
                $"Completed booking '{Id}' cannot be cancelled."));
        }

        CancellationEvaluation evaluation = cancellationPolicy.Evaluate(
            Stay.CheckIn,
            PricePerNight,
            nowUtc);

        if (!evaluation.IsAllowed)
        {
            return Result.Failure(Error.Conflict(
                evaluation.DenialCode ?? "Booking.CancellationWindowClosed",
                evaluation.DenialTitle ?? "Cancellation window closed",
                evaluation.DenialMessage ?? $"Booking '{Id}' cannot be cancelled."));
        }

        Status = BookingStatus.Cancelled;
        CancelledAtUtc = nowUtc;
        CancellationFee = evaluation.Fee;

        RaiseDomainEvent(new BookingCancelledDomainEvent(
            Guid.CreateVersion7(),
            nowUtc,
            Id,
            HotelId,
            HotelName,
            RoomTypeId,
            RoomTypeName,
            GuestName,
            GuestEmail,
            Stay,
            evaluation.Fee));

        return Result.Success();
    }

    public Result Complete(DateTimeOffset nowUtc)
    {
        if (Status != BookingStatus.Confirmed)
        {
            return Result.Failure(Error.Conflict(
                "Booking.InvalidTransition",
                "Invalid booking transition",
                $"Booking '{Id}' cannot be completed from status '{Status}'."));
        }

        Status = BookingStatus.Completed;
        CompletedAtUtc = nowUtc;

        RaiseDomainEvent(new BookingCompletedDomainEvent(
            Guid.CreateVersion7(),
            nowUtc,
            Id,
            HotelId));

        return Result.Success();
    }
}
