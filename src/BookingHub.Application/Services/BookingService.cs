using BookingHub.Application.Abstractions.Persistence;
using BookingHub.Application.Configuration;
using BookingHub.Application.Dtos;
using BookingHub.Domain.Entities;
using BookingHub.Domain.Identifiers;
using BookingHub.Domain.Policies;
using BookingHub.Domain.Primitives;
using BookingHub.Domain.ValueObjects;
using Microsoft.Extensions.Options;

namespace BookingHub.Application.Services;

public sealed class BookingService(
    IBookingRepository bookings,
    IRoomInventoryRepository inventories,
    IUnitOfWork unitOfWork,
    IPricingPolicy pricingPolicy,
    ICancellationPolicy cancellationPolicy,
    IOptions<BookingOptions> options,
    TimeProvider timeProvider) : IBookingService
{
    private BookingOptions Options => options.Value;

    public async Task<Result<BookingResponse>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        Booking? booking = await bookings.GetByIdNoTrackingAsync(BookingId.From(id), cancellationToken);
        if (booking is null)
        {
            return Result<BookingResponse>.Failure(Error.NotFound(
                "Booking.NotFound",
                "Booking not found",
                $"Booking '{id}' was not found."));
        }

        return Result<BookingResponse>.Success(booking.ToResponse(booking.RoomType.Hotel, booking.RoomType));
    }

    public async Task<Result<BookingResponse>> CreateAsync(
        CreateBookingRequest request,
        CancellationToken cancellationToken)
    {
        Result<DateRange> stayResult = DateRange.Create(request.CheckIn, request.CheckOut);
        if (stayResult.IsFailure)
        {
            return Result<BookingResponse>.Failure(stayResult.Error!);
        }

        Result<Email> emailResult = Email.Create(request.GuestEmail);
        if (emailResult.IsFailure)
        {
            return Result<BookingResponse>.Failure(emailResult.Error!);
        }

        RoomType? roomType = await bookings.GetRoomTypeWithHotelNoTrackingAsync(
            RoomTypeId.From(request.RoomTypeId),
            cancellationToken);
        if (roomType is null)
        {
            return Result<BookingResponse>.Failure(Error.NotFound(
                "RoomType.NotFound",
                "Room type not found",
                $"Room type '{request.RoomTypeId}' was not found."));
        }

        DateTimeOffset nowUtc = timeProvider.GetUtcNow();
        DateRange stay = stayResult.Value!;

        Result<Booking> bookingResult = Booking.Create(
            roomType.Id,
            request.GuestName,
            emailResult.Value!,
            stay,
            request.Guests,
            roomType.Capacity,
            roomType.PricePerNight,
            pricingPolicy,
            Options.MaxNights,
            nowUtc);

        if (bookingResult.IsFailure)
        {
            return Result<BookingResponse>.Failure(bookingResult.Error!);
        }

        Booking booking = bookingResult.Value!;

        await using IUnitOfWorkTransaction transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

        IReadOnlyList<RoomInventory> existingInventories = await inventories.GetForStayAsync(
            roomType.Id,
            stay,
            cancellationToken);
        Dictionary<DateOnly, RoomInventory> inventoryByDate = existingInventories.ToDictionary(inv => inv.Date);
        List<RoomInventory> newInventories = [];

        foreach (DateOnly night in stay.EnumerateNights())
        {
            if (inventoryByDate.TryGetValue(night, out RoomInventory? existing))
            {
                Result reserveResult = existing.Reserve(1);
                if (reserveResult.IsFailure)
                {
                    return Result<BookingResponse>.Failure(Error.Conflict(
                        "Inventory.NoAvailability",
                        "No rooms available",
                        FormattableString.Invariant(
                            $"No '{roomType.Name}' rooms are available from {stay.CheckIn:yyyy-MM-dd} to {stay.CheckOut:yyyy-MM-dd}.")));
                }
            }
            else
            {
                Result<RoomInventory> createInventoryResult = RoomInventory.Create(
                    roomType.Id,
                    night,
                    roomType.Count);
                if (createInventoryResult.IsFailure)
                {
                    return Result<BookingResponse>.Failure(createInventoryResult.Error!);
                }

                RoomInventory created = createInventoryResult.Value!;
                Result reserveResult = created.Reserve(1);
                if (reserveResult.IsFailure)
                {
                    return Result<BookingResponse>.Failure(Error.Conflict(
                        "Inventory.NoAvailability",
                        "No rooms available",
                        FormattableString.Invariant(
                            $"No '{roomType.Name}' rooms are available from {stay.CheckIn:yyyy-MM-dd} to {stay.CheckOut:yyyy-MM-dd}.")));
                }

                newInventories.Add(created);
            }
        }

        if (newInventories.Count > 0)
        {
            await inventories.AddRangeAsync(newInventories, cancellationToken);
        }

        Result confirmResult = booking.Confirm(nowUtc);
        if (confirmResult.IsFailure)
        {
            return Result<BookingResponse>.Failure(confirmResult.Error!);
        }

        try
        {
            await bookings.AddAsync(booking, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return Result<BookingResponse>.Success(booking.ToResponse(roomType.Hotel, roomType));
        }
        catch (PersistenceConflictException ex)
            when (ex.Kind is PersistenceConflictKind.ConcurrencyConflict or PersistenceConflictKind.UniqueViolation)
        {
            return Result<BookingResponse>.Failure(Error.Conflict(
                "Inventory.ConcurrencyConflict",
                "No rooms available",
                FormattableString.Invariant(
                    $"No '{roomType.Name}' rooms are available from {stay.CheckIn:yyyy-MM-dd} to {stay.CheckOut:yyyy-MM-dd}.")));
        }
    }

    public async Task<Result<BookingResponse>> CancelAsync(Guid id, CancellationToken cancellationToken)
    {
        await using IUnitOfWorkTransaction transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

        Booking? booking = await bookings.GetByIdAsync(BookingId.From(id), cancellationToken);
        if (booking is null)
        {
            return Result<BookingResponse>.Failure(Error.NotFound(
                "Booking.NotFound",
                "Booking not found",
                $"Booking '{id}' was not found."));
        }

        DateTimeOffset nowUtc = timeProvider.GetUtcNow();
        Result cancelResult = booking.Cancel(nowUtc, cancellationPolicy);
        if (cancelResult.IsFailure)
        {
            return Result<BookingResponse>.Failure(cancelResult.Error!);
        }

        IReadOnlyList<RoomInventory> stayInventories = await inventories.GetForStayAsync(
            booking.RoomTypeId,
            booking.Stay,
            cancellationToken);

        foreach (RoomInventory inventory in stayInventories)
        {
            if (inventory.ReservedCount > 0)
            {
                Result releaseResult = inventory.Release(1);
                if (releaseResult.IsFailure)
                {
                    return Result<BookingResponse>.Failure(releaseResult.Error!);
                }
            }
        }

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return Result<BookingResponse>.Success(
                booking.ToResponse(booking.RoomType.Hotel, booking.RoomType));
        }
        catch (PersistenceConflictException ex) when (ex.Kind == PersistenceConflictKind.ConcurrencyConflict)
        {
            return Result<BookingResponse>.Failure(Error.Conflict(
                "Booking.ConcurrencyConflict",
                "Concurrency conflict",
                $"Booking '{id}' could not be cancelled due to a concurrent modification. Please retry."));
        }
    }

    public async Task<Result<BookingResponse>> CompleteAsync(Guid id, CancellationToken cancellationToken)
    {
        Booking? booking = await bookings.GetByIdAsync(BookingId.From(id), cancellationToken);
        if (booking is null)
        {
            return Result<BookingResponse>.Failure(Error.NotFound(
                "Booking.NotFound",
                "Booking not found",
                $"Booking '{id}' was not found."));
        }

        Result completeResult = booking.Complete(timeProvider.GetUtcNow());
        if (completeResult.IsFailure)
        {
            return Result<BookingResponse>.Failure(completeResult.Error!);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<BookingResponse>.Success(
            booking.ToResponse(booking.RoomType.Hotel, booking.RoomType));
    }
}
