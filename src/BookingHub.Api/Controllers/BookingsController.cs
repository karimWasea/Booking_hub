using BookingHub.Api.Data;
using BookingHub.Api.Dtos;
using BookingHub.Api.Entities;
using BookingHub.Api.Helpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BookingHub.Api.Controllers;

[ApiController]
[Route("bookings")]
public class BookingsController(AppDbContext dbContext, TimeProvider timeProvider) : ControllerBase
{
    [HttpGet("{id:guid}")]
    [ProducesResponseType<BookingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BookingResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        Booking? booking = await dbContext.Bookings
            .AsNoTracking()
            .Include(b => b.RoomType)
            .ThenInclude(rt => rt.Hotel)
            .FirstOrDefaultAsync(b => b.Id == id, cancellationToken);

        if (booking is null)
        {
            return NotFound();
        }

        return Ok(booking.ToResponse(booking.RoomType.Hotel, booking.RoomType));
    }

    [HttpPost]
    [ProducesResponseType<BookingResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BookingResponse>> Create(
        CreateBookingRequest request,
        CancellationToken cancellationToken)
    {
        DateOnly today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        if (request.CheckIn < today)
        {
            ModelState.AddModelError(nameof(request.CheckIn), "Check-in date cannot be in the past.");
        }

        if (request.CheckOut <= request.CheckIn)
        {
            ModelState.AddModelError(nameof(request.CheckOut), "Check-out date must be after check-in date.");
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        // Lock the room_type row to prevent concurrent overbooking on the last room.
        RoomType? roomType = await dbContext.RoomTypes
            .FromSqlInterpolated($"SELECT * FROM room_types WHERE \"Id\" = {request.RoomTypeId} FOR UPDATE")
            .Include(rt => rt.Hotel)
            .OrderBy(rt => rt.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (roomType is null)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Room type not found",
                Detail = $"Room type '{request.RoomTypeId}' was not found.",
                Status = StatusCodes.Status404NotFound
            });
        }

        if (request.Guests > roomType.Capacity)
        {
            ModelState.AddModelError(
                nameof(request.Guests),
                $"Room type '{roomType.Name}' accommodates at most {roomType.Capacity} guest(s).");
            return ValidationProblem(ModelState);
        }

        List<(DateOnly CheckIn, DateOnly CheckOut)> overlappingBookings = await dbContext.Bookings
            .AsNoTracking()
            .Where(b =>
                b.RoomTypeId == roomType.Id &&
                b.Status != BookingStatus.Cancelled &&
                b.CheckIn < request.CheckOut &&
                b.CheckOut > request.CheckIn)
            .Select(b => new ValueTuple<DateOnly, DateOnly>(b.CheckIn, b.CheckOut))
            .ToListAsync(cancellationToken);

        int maxOccupied = RoomAvailability.GetMaxOccupiedRooms(
            request.CheckIn,
            request.CheckOut,
            overlappingBookings);

        if (maxOccupied >= roomType.Count)
        {
            return Conflict(new ProblemDetails
            {
                Title = "No rooms available",
                Detail = $"No '{roomType.Name}' rooms are available from {request.CheckIn:yyyy-MM-dd} to {request.CheckOut:yyyy-MM-dd}.",
                Status = StatusCodes.Status409Conflict
            });
        }

        int nights = request.CheckOut.DayNumber - request.CheckIn.DayNumber;
        Booking booking = new()
        {
            Id = Guid.CreateVersion7(),
            RoomTypeId = roomType.Id,
            GuestName = request.GuestName.Trim(),
            GuestEmail = request.GuestEmail.Trim(),
            CheckIn = request.CheckIn,
            CheckOut = request.CheckOut,
            Guests = request.Guests,
            TotalPrice = nights * roomType.PricePerNight,
            Status = BookingStatus.Confirmed,
            CreatedAtUtc = timeProvider.GetUtcNow()
        };

        dbContext.Bookings.Add(booking);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        BookingResponse response = booking.ToResponse(roomType.Hotel, roomType);
        return CreatedAtAction(nameof(GetById), new { id = booking.Id }, response);
    }

    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType<BookingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BookingResponse>> Cancel(Guid id, CancellationToken cancellationToken)
    {
        Booking? booking = await dbContext.Bookings
            .Include(b => b.RoomType)
            .ThenInclude(rt => rt.Hotel)
            .FirstOrDefaultAsync(b => b.Id == id, cancellationToken);

        if (booking is null)
        {
            return NotFound();
        }

        if (booking.Status == BookingStatus.Cancelled)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Booking already cancelled",
                Detail = $"Booking '{id}' has already been cancelled.",
                Status = StatusCodes.Status409Conflict
            });
        }

        DateOnly today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        if (today > booking.CheckIn)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Cannot cancel booking after check-in",
                Detail = $"Booking '{id}' cannot be cancelled after its check-in date ({booking.CheckIn:yyyy-MM-dd}).",
                Status = StatusCodes.Status409Conflict
            });
        }

        booking.Status = BookingStatus.Cancelled;
        booking.CancelledAtUtc = timeProvider.GetUtcNow();
        await dbContext.SaveChangesAsync(cancellationToken);

        return Ok(booking.ToResponse(booking.RoomType.Hotel, booking.RoomType));
    }
}
