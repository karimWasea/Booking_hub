using BookingHub.Application.Abstractions.Persistence;
using BookingHub.Application.Configuration;
using BookingHub.Domain.Entities;
using BookingHub.Domain.Identifiers;
using BookingHub.Domain.Policies;
using BookingHub.Domain.Primitives;
using BookingHub.Domain.ValueObjects;
using Mediator;
using Microsoft.Extensions.Options;

namespace BookingHub.Application.Features.Bookings.CreateBooking;

public sealed class CreateBookingCommandHandler(
    IBookingRepository bookings,
    IRoomInventoryRepository inventories,
    IUnitOfWork unitOfWork,
    IPricingPolicy pricingPolicy,
    IOptions<BookingOptions> options,
    TimeProvider timeProvider) : ICommandHandler<CreateBookingCommand, Result<Guid>>
{
    private BookingOptions Options => options.Value;

    public async ValueTask<Result<Guid>> Handle(
        CreateBookingCommand command,
        CancellationToken cancellationToken)
    {
        Result<DateRange> stayResult = DateRange.Create(command.CheckIn, command.CheckOut);
        if (stayResult.IsFailure)
        {
            return Result<Guid>.Failure(stayResult.Error!);
        }

        Result<Email> emailResult = Email.Create(command.GuestEmail);
        if (emailResult.IsFailure)
        {
            return Result<Guid>.Failure(emailResult.Error!);
        }

        RoomType? roomType = await bookings.GetRoomTypeWithHotelNoTrackingAsync(
            RoomTypeId.From(command.RoomTypeId),
            cancellationToken);
        if (roomType is null)
        {
            return Result<Guid>.Failure(Error.NotFound(
                "RoomType.NotFound",
                "Room type not found",
                $"Room type '{command.RoomTypeId}' was not found."));
        }

        DateTimeOffset nowUtc = timeProvider.GetUtcNow();
        DateRange stay = stayResult.Value!;

        Result<Booking> bookingResult = Booking.Create(
            roomType.Id,
            command.GuestName,
            emailResult.Value!,
            stay,
            command.Guests,
            roomType.Capacity,
            roomType.PricePerNight,
            pricingPolicy,
            Options.MaxNights,
            nowUtc);

        if (bookingResult.IsFailure)
        {
            return Result<Guid>.Failure(bookingResult.Error!);
        }

        Booking booking = bookingResult.Value!;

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
                    return Result<Guid>.Failure(NoAvailability(roomType, stay));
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
                    return Result<Guid>.Failure(createInventoryResult.Error!);
                }

                RoomInventory created = createInventoryResult.Value!;
                Result reserveResult = created.Reserve(1);
                if (reserveResult.IsFailure)
                {
                    return Result<Guid>.Failure(NoAvailability(roomType, stay));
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
            return Result<Guid>.Failure(confirmResult.Error!);
        }

        try
        {
            await bookings.AddAsync(booking, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result<Guid>.Success(booking.Id.Value);
        }
        catch (PersistenceConflictException ex)
            when (ex.Kind is PersistenceConflictKind.ConcurrencyConflict or PersistenceConflictKind.UniqueViolation)
        {
            return Result<Guid>.Failure(NoAvailability(roomType, stay));
        }
    }

    private static Error NoAvailability(RoomType roomType, DateRange stay) =>
        Error.Conflict(
            "Inventory.NoAvailability",
            "No rooms available",
            FormattableString.Invariant(
                $"No '{roomType.Name}' rooms are available from {stay.CheckIn:yyyy-MM-dd} to {stay.CheckOut:yyyy-MM-dd}."));
}
