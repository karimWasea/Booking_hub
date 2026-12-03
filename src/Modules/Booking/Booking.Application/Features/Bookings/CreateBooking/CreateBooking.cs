using BookingHub.BuildingBlocks.Application.Abstractions.Persistence;
using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.Modules.Booking.Application.Abstractions;
using BookingHub.Modules.Booking.Application.Configuration;
using BookingHub.Modules.Booking.Domain.Entities;
using BookingHub.Modules.Booking.Domain.Identifiers;
using BookingHub.Modules.Booking.Domain.Policies;
using BookingHub.Modules.Booking.Domain.ValueObjects;
using BookingHub.Modules.Catalog.Contracts;
using FluentValidation;
using Mediator;
using Microsoft.Extensions.Options;
using BookingEntity = BookingHub.Modules.Booking.Domain.Entities.Booking;

namespace BookingHub.Modules.Booking.Application.Features.Bookings.CreateBooking;

public sealed record CreateBookingCommand(
    Guid RoomTypeId,
    string GuestName,
    string GuestEmail,
    DateOnly CheckIn,
    DateOnly CheckOut,
    int Guests) : IBookingCommand<Result<Guid>>;

public sealed class CreateBookingCommandValidator : AbstractValidator<CreateBookingCommand>
{
    public CreateBookingCommandValidator(TimeProvider timeProvider)
    {
        RuleFor(x => x.RoomTypeId)
            .NotEmpty();

        RuleFor(x => x.GuestName)
            .NotEmpty()
            .MaximumLength(BookingEntity.MaxGuestNameLength);

        RuleFor(x => x.GuestEmail)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(Email.MaxLength);

        RuleFor(x => x.CheckIn)
            .Must(checkIn => checkIn >= DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime))
            .WithMessage("Check-in date cannot be in the past.");

        RuleFor(x => x.CheckOut)
            .GreaterThan(x => x.CheckIn)
            .WithMessage("Check-out date must be after check-in date.");

        RuleFor(x => x.Guests)
            .InclusiveBetween(1, 20);
    }
}

public sealed class CreateBookingCommandHandler(
    IBookingRepository bookings,
    IRoomInventoryRepository inventories,
    ICatalogApi catalogApi,
    IBookingUnitOfWork unitOfWork,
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

        CatalogRoomTypeDto? roomType = await catalogApi.GetRoomTypeAsync(
            command.RoomTypeId,
            cancellationToken);

        if (roomType is null)
        {
            return Result<Guid>.Failure(Error.NotFound(
                "RoomType.NotFound",
                "Room type not found",
                $"Room type '{command.RoomTypeId}' was not found."));
        }

        Result<Money> priceResult = Money.Create(roomType.PricePerNight, roomType.Currency);
        if (priceResult.IsFailure)
        {
            return Result<Guid>.Failure(priceResult.Error!);
        }

        DateTimeOffset nowUtc = timeProvider.GetUtcNow();
        DateRange stay = stayResult.Value!;
        RoomTypeRefId roomTypeRefId = RoomTypeRefId.From(roomType.RoomTypeId);

        Result<BookingEntity> bookingResult = BookingEntity.Create(
            HotelRefId.From(roomType.HotelId),
            roomType.HotelName,
            roomType.HotelCity,
            roomTypeRefId,
            roomType.Name,
            command.GuestName,
            emailResult.Value!,
            stay,
            command.Guests,
            roomType.Capacity,
            priceResult.Value!,
            pricingPolicy,
            Options.MaxNights,
            nowUtc);

        if (bookingResult.IsFailure)
        {
            return Result<Guid>.Failure(bookingResult.Error!);
        }

        BookingEntity booking = bookingResult.Value!;

        IReadOnlyList<RoomInventory> existingInventories = await inventories.GetForStayAsync(
            roomTypeRefId,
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
                    return Result<Guid>.Failure(NoAvailability(roomType.Name, stay));
                }
            }
            else
            {
                Result<RoomInventory> createInventoryResult = RoomInventory.Create(
                    roomTypeRefId,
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
                    return Result<Guid>.Failure(NoAvailability(roomType.Name, stay));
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
            return Result<Guid>.Failure(NoAvailability(roomType.Name, stay));
        }
    }

    private static Error NoAvailability(string roomTypeName, DateRange stay) =>
        Error.Conflict(
            "Inventory.NoAvailability",
            "No rooms available",
            FormattableString.Invariant(
                $"No '{roomTypeName}' rooms are available from {stay.CheckIn:yyyy-MM-dd} to {stay.CheckOut:yyyy-MM-dd}."));
}
