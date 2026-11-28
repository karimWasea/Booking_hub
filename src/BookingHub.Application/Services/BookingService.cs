using BookingHub.Application.Abstractions.Persistence;
using BookingHub.Application.Common;
using BookingHub.Application.Configuration;
using BookingHub.Application.Dtos;
using BookingHub.Domain.Entities;
using BookingHub.Domain.Services;
using BookingHub.Domain.ValueObjects;
using Microsoft.Extensions.Options;

namespace BookingHub.Application.Services;

public sealed class BookingService(
    IBookingRepository bookings,
    IUnitOfWork unitOfWork,
    IOptions<BookingOptions> options,
    TimeProvider timeProvider) : IBookingService
{
    private BookingOptions Options => options.Value;

    public async Task<Result<BookingResponse>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        Booking? booking = await bookings.GetByIdNoTrackingAsync(id, cancellationToken);
        if (booking is null)
        {
            return Result<BookingResponse>.Failure(ServiceError.NotFound(
                "Booking not found",
                $"Booking '{id}' was not found."));
        }

        return Result<BookingResponse>.Success(booking.ToResponse(booking.RoomType.Hotel, booking.RoomType));
    }

    public async Task<Result<BookingResponse>> CreateAsync(
        CreateBookingRequest request,
        CancellationToken cancellationToken)
    {
        if (request.CheckOut <= request.CheckIn)
        {
            return Result<BookingResponse>.Failure(ServiceError.Validation(
                nameof(CreateBookingRequest.CheckOut),
                "Check-out date must be after check-in date."));
        }

        if (!BookingPolicy.IsWithinMaxNights(request.CheckIn, request.CheckOut, Options.MaxNights))
        {
            return Result<BookingResponse>.Failure(ServiceError.Validation(
                nameof(CreateBookingRequest.CheckOut),
                $"Bookings cannot exceed {Options.MaxNights} night(s)."));
        }

        await using IUnitOfWorkTransaction transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

        // Lock the room_type row to prevent concurrent overbooking on the last room.
        RoomType? roomType = await bookings.GetRoomTypeForUpdateAsync(request.RoomTypeId, cancellationToken);
        if (roomType is null)
        {
            return Result<BookingResponse>.Failure(ServiceError.NotFound(
                "Room type not found",
                $"Room type '{request.RoomTypeId}' was not found."));
        }

        if (request.Guests > roomType.Capacity)
        {
            return Result<BookingResponse>.Failure(ServiceError.Validation(
                nameof(CreateBookingRequest.Guests),
                $"Room type '{roomType.Name}' accommodates at most {roomType.Capacity} guest(s)."));
        }

        IReadOnlyList<DateRange> overlapping = await bookings.GetOverlappingBookingsAsync(
            roomType.Id,
            request.CheckIn,
            request.CheckOut,
            cancellationToken);

        int maxOccupied = RoomAvailability.GetMaxOccupiedRooms(
            request.CheckIn,
            request.CheckOut,
            overlapping);

        if (maxOccupied >= roomType.Count)
        {
            return Result<BookingResponse>.Failure(ServiceError.Conflict(
                "No rooms available",
                $"No '{roomType.Name}' rooms are available from {request.CheckIn:yyyy-MM-dd} to {request.CheckOut:yyyy-MM-dd}."));
        }

        Booking booking = new()
        {
            Id = Guid.CreateVersion7(),
            RoomTypeId = roomType.Id,
            GuestName = request.GuestName.Trim(),
            GuestEmail = request.GuestEmail.Trim(),
            CheckIn = request.CheckIn,
            CheckOut = request.CheckOut,
            Guests = request.Guests,
            TotalPrice = BookingPolicy.CalculateTotalPrice(
                request.CheckIn,
                request.CheckOut,
                roomType.PricePerNight),
            Status = BookingStatus.Confirmed,
            CreatedAtUtc = timeProvider.GetUtcNow()
        };

        await bookings.AddAsync(booking, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return Result<BookingResponse>.Success(booking.ToResponse(roomType.Hotel, roomType));
    }

    public async Task<Result<BookingResponse>> CancelAsync(Guid id, CancellationToken cancellationToken)
    {
        await using IUnitOfWorkTransaction transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

        // Lock the booking row so concurrent cancellations serialize and only one succeeds.
        Booking? booking = await bookings.GetForCancellationAsync(id, cancellationToken);
        if (booking is null)
        {
            return Result<BookingResponse>.Failure(ServiceError.NotFound(
                "Booking not found",
                $"Booking '{id}' was not found."));
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        CancellationFailure failure = BookingPolicy.GetCancellationFailure(
            booking.Status,
            booking.CheckIn,
            now,
            Options.CancellationHours);

        if (failure == CancellationFailure.AlreadyCancelled)
        {
            return Result<BookingResponse>.Failure(ServiceError.Conflict(
                "Booking already cancelled",
                $"Booking '{id}' has already been cancelled."));
        }

        if (failure == CancellationFailure.CancellationWindowClosed)
        {
            string title;
            string detail;
            if (Options.CancellationHours == 0)
            {
                title = "Cannot cancel booking after check-in";
                detail = $"Booking '{id}' cannot be cancelled after its check-in date ({booking.CheckIn:yyyy-MM-dd}).";
            }
            else
            {
                DateTimeOffset deadline = BookingPolicy.GetCancellationDeadline(
                    booking.CheckIn,
                    Options.CancellationHours);
                title = "Cancellation window closed";
                detail =
                    $"Booking '{id}' can no longer be cancelled; the cancellation deadline ({deadline:yyyy-MM-dd HH:mm} UTC) has passed.";
            }

            return Result<BookingResponse>.Failure(ServiceError.Conflict(title, detail));
        }

        booking.Status = BookingStatus.Cancelled;
        booking.CancelledAtUtc = now;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return Result<BookingResponse>.Success(
            booking.ToResponse(booking.RoomType.Hotel, booking.RoomType));
    }
}
