using BookingHub.Domain.Events;
using BookingHub.Domain.Identifiers;
using BookingHub.Domain.Policies;
using BookingHub.Domain.Primitives;
using BookingHub.Domain.ValueObjects;

namespace BookingHub.Domain.Entities;

public sealed class Booking : AggregateRoot<BookingId>
{
    public const int MaxGuestNameLength = 200;

    private Booking()
    {
    }

    private Booking(
        BookingId id,
        RoomTypeId roomTypeId,
        string guestName,
        Email guestEmail,
        DateRange stay,
        int guests,
        Money pricePerNight,
        Money totalPrice,
        DateTimeOffset createdAtUtc)
        : base(id)
    {
        RoomTypeId = roomTypeId;
        GuestName = guestName;
        GuestEmail = guestEmail;
        Stay = stay;
        Guests = guests;
        PricePerNight = pricePerNight;
        TotalPrice = totalPrice;
        Status = BookingStatus.Pending;
        CreatedAtUtc = createdAtUtc;
    }

    public RoomTypeId RoomTypeId { get; private set; }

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

    public RoomType RoomType { get; private set; } = null!;

    public static Result<Booking> Create(
        RoomTypeId roomTypeId,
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

        if (roomTypeId == RoomTypeId.Empty)
        {
            return Result<Booking>.Failure(Error.Validation(
                "Booking.EmptyRoomTypeId",
                nameof(RoomTypeId),
                "Room type ID is required."));
        }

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
            roomTypeId,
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
            booking.RoomTypeId,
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
            RoomTypeId,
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
            Id));

        return Result.Success();
    }
}
