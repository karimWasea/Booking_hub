using BookingHub.Api.Data;
using BookingHub.Api.Dtos;
using BookingHub.Api.Entities;
using BookingHub.Api.Helpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BookingHub.Api.Controllers;

[ApiController]
[Route("hotels")]
public class HotelsController(AppDbContext dbContext, TimeProvider timeProvider) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<HotelResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<HotelResponse>>> GetAll(CancellationToken cancellationToken)
    {
        List<HotelResponse> hotels = await dbContext.Hotels
            .AsNoTracking()
            .OrderBy(h => h.Name)
            .Select(HotelMappings.ToResponseExpression)
            .ToListAsync(cancellationToken);

        return Ok(hotels);
    }

    [HttpGet("search")]
    [ProducesResponseType<PagedResponse<HotelSearchItemResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResponse<HotelSearchItemResponse>>> Search(
        [FromQuery] SearchHotelsRequest request,
        CancellationToken cancellationToken)
    {
        if (request.CheckIn.HasValue != request.CheckOut.HasValue)
        {
            ModelState.AddModelError(
                nameof(request.CheckIn),
                "Both checkIn and checkOut must be provided together.");
            return ValidationProblem(ModelState);
        }

        int? nights = null;
        if (request.CheckIn.HasValue && request.CheckOut.HasValue)
        {
            DateOnly today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
            if (request.CheckIn.Value < today)
            {
                ModelState.AddModelError(nameof(request.CheckIn), "Check-in date cannot be in the past.");
            }

            if (request.CheckOut.Value <= request.CheckIn.Value)
            {
                ModelState.AddModelError(nameof(request.CheckOut), "Check-out date must be after check-in date.");
            }

            if (!ModelState.IsValid)
            {
                return ValidationProblem(ModelState);
            }

            nights = request.CheckOut.Value.DayNumber - request.CheckIn.Value.DayNumber;
        }

        int guests = request.Guests ?? 1;
        int page = request.Page ?? 1;
        int pageSize = request.PageSize ?? 10;

        IQueryable<Hotel> query = dbContext.Hotels.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.City))
        {
            string cityFilter = request.City.Trim().ToLower();
            query = query.Where(h => h.City.ToLower().Contains(cityFilter));
        }

        if (request.CheckIn.HasValue && request.CheckOut.HasValue)
        {
            DateOnly from = request.CheckIn.Value;
            DateOnly to = request.CheckOut.Value;

            query = query.Where(h => h.RoomTypes.Any(rt =>
                rt.Capacity >= guests &&
                rt.Count > 0 &&
                dbContext.Bookings.Count(b =>
                    b.RoomTypeId == rt.Id &&
                    b.Status != BookingStatus.Cancelled &&
                    b.CheckIn <= from &&
                    from < b.CheckOut) < rt.Count &&
                !dbContext.Bookings.Any(s =>
                    s.RoomTypeId == rt.Id &&
                    s.Status != BookingStatus.Cancelled &&
                    s.CheckIn > from &&
                    s.CheckIn < to &&
                    dbContext.Bookings.Count(b =>
                        b.RoomTypeId == rt.Id &&
                        b.Status != BookingStatus.Cancelled &&
                        b.CheckIn <= s.CheckIn &&
                        s.CheckIn < b.CheckOut) >= rt.Count)));
        }
        else
        {
            query = query.Where(h => h.RoomTypes.Any(rt => rt.Capacity >= guests && rt.Count > 0));
        }

        int totalCount = await query.CountAsync(cancellationToken);

        var pagedHotels = await query
            .OrderByDescending(h => h.Stars)
            .ThenBy(h => h.Name)
            .ThenBy(h => h.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(h => new
            {
                h.Id,
                h.Name,
                h.City,
                h.Address,
                h.Stars,
                h.Description,
                RoomTypes = h.RoomTypes
                    .Where(rt => rt.Capacity >= guests && rt.Count > 0)
                    .OrderBy(rt => rt.PricePerNight)
                    .ThenBy(rt => rt.Name)
                    .Select(rt => new
                    {
                        rt.Id,
                        rt.Name,
                        rt.Capacity,
                        rt.PricePerNight,
                        rt.Count
                    })
                    .ToList()
            })
            .ToListAsync(cancellationToken);

        Dictionary<Guid, List<(DateOnly CheckIn, DateOnly CheckOut)>> bookingsByRoomType = new();
        if (request.CheckIn.HasValue && request.CheckOut.HasValue && pagedHotels.Count > 0)
        {
            DateOnly from = request.CheckIn.Value;
            DateOnly to = request.CheckOut.Value;
            List<Guid> roomTypeIds = pagedHotels
                .SelectMany(h => h.RoomTypes.Select(rt => rt.Id))
                .ToList();

            var overlapping = await dbContext.Bookings
                .AsNoTracking()
                .Where(b =>
                    roomTypeIds.Contains(b.RoomTypeId) &&
                    b.Status != BookingStatus.Cancelled &&
                    b.CheckIn < to &&
                    b.CheckOut > from)
                .Select(b => new { b.RoomTypeId, b.CheckIn, b.CheckOut })
                .ToListAsync(cancellationToken);

            bookingsByRoomType = overlapping
                .GroupBy(b => b.RoomTypeId)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(x => (x.CheckIn, x.CheckOut)).ToList());
        }

        List<HotelSearchItemResponse> items = pagedHotels
            .Select(h =>
            {
                List<AvailableRoomTypeResponse> availableRoomTypes = h.RoomTypes
                    .Select(rt =>
                    {
                        int availableCount = rt.Count;
                        if (request.CheckIn.HasValue && request.CheckOut.HasValue)
                        {
                            List<(DateOnly CheckIn, DateOnly CheckOut)> active =
                                bookingsByRoomType.GetValueOrDefault(rt.Id) ?? [];
                            int maxOccupied = RoomAvailability.GetMaxOccupiedRooms(
                                request.CheckIn.Value,
                                request.CheckOut.Value,
                                active);
                            availableCount = rt.Count - maxOccupied;
                        }

                        return new AvailableRoomTypeResponse(
                            rt.Id,
                            rt.Name,
                            rt.Capacity,
                            rt.PricePerNight,
                            availableCount,
                            nights.HasValue ? nights.Value * rt.PricePerNight : null);
                    })
                    .Where(rt => rt.AvailableCount > 0)
                    .ToList();

                return new HotelSearchItemResponse(
                    h.Id,
                    h.Name,
                    h.City,
                    h.Address,
                    h.Stars,
                    h.Description,
                    availableRoomTypes);
            })
            .ToList();

        int totalPages = totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)pageSize);
        return Ok(new PagedResponse<HotelSearchItemResponse>(items, page, pageSize, totalCount, totalPages));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<HotelResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<HotelResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        HotelResponse? hotel = await dbContext.Hotels
            .AsNoTracking()
            .Where(h => h.Id == id)
            .Select(HotelMappings.ToResponseExpression)
            .FirstOrDefaultAsync(cancellationToken);

        if (hotel is null)
        {
            return NotFound();
        }

        return Ok(hotel);
    }

    [HttpPost]
    [ProducesResponseType<HotelResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<HotelResponse>> Create(
        CreateHotelRequest request,
        CancellationToken cancellationToken)
    {
        Hotel hotel = request.ToEntity();

        dbContext.Hotels.Add(hotel);
        await dbContext.SaveChangesAsync(cancellationToken);

        HotelResponse response = hotel.ToResponse();
        return CreatedAtAction(nameof(GetById), new { id = hotel.Id }, response);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<HotelResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<HotelResponse>> Update(
        Guid id,
        UpdateHotelRequest request,
        CancellationToken cancellationToken)
    {
        Hotel? hotel = await dbContext.Hotels
            .FirstOrDefaultAsync(h => h.Id == id, cancellationToken);

        if (hotel is null)
        {
            return NotFound();
        }

        request.ApplyTo(hotel);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Ok(hotel.ToResponse());
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        Hotel? hotel = await dbContext.Hotels
            .FirstOrDefaultAsync(h => h.Id == id, cancellationToken);

        if (hotel is null)
        {
            return NotFound();
        }

        bool hasBookings = await dbContext.Bookings
            .AsNoTracking()
            .AnyAsync(b => b.RoomType.HotelId == id, cancellationToken);

        if (hasBookings)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Hotel has bookings",
                Detail = "Cannot delete a hotel that has existing bookings.",
                Status = StatusCodes.Status409Conflict
            });
        }

        dbContext.Hotels.Remove(hotel);
        await dbContext.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    [HttpGet("{id:guid}/room-types")]
    [ProducesResponseType<IReadOnlyList<RoomTypeResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<RoomTypeResponse>>> GetRoomTypes(
        Guid id,
        CancellationToken cancellationToken)
    {
        bool hotelExists = await HotelExistsAsync(id, cancellationToken);

        if (!hotelExists)
        {
            return NotFound();
        }

        List<RoomTypeResponse> roomTypes = await dbContext.RoomTypes
            .AsNoTracking()
            .Where(rt => rt.HotelId == id)
            .OrderBy(rt => rt.PricePerNight)
            .ThenBy(rt => rt.Name)
            .Select(RoomTypeMappings.ToResponseExpression)
            .ToListAsync(cancellationToken);

        return Ok(roomTypes);
    }

    [HttpPost("{id:guid}/room-types")]
    [ProducesResponseType<RoomTypeResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RoomTypeResponse>> CreateRoomType(
        Guid id,
        CreateRoomTypeRequest request,
        CancellationToken cancellationToken)
    {
        bool hotelExists = await HotelExistsAsync(id, cancellationToken);

        if (!hotelExists)
        {
            return NotFound();
        }

        string normalizedName = request.Name.Trim();
        bool duplicateExists = await dbContext.RoomTypes
            .AsNoTracking()
            .AnyAsync(
                rt => rt.HotelId == id && rt.Name.ToLower() == normalizedName.ToLower(),
                cancellationToken);

        if (duplicateExists)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Duplicate room type",
                Detail = $"A room type named '{normalizedName}' already exists for this hotel.",
                Status = StatusCodes.Status409Conflict
            });
        }

        RoomType roomType = request.ToEntity(id);
        dbContext.RoomTypes.Add(roomType);
        await dbContext.SaveChangesAsync(cancellationToken);

        RoomTypeResponse response = roomType.ToResponse();
        return CreatedAtAction(nameof(GetRoomTypes), new { id }, response);
    }

    private Task<bool> HotelExistsAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Hotels
            .AsNoTracking()
            .AnyAsync(h => h.Id == id, cancellationToken);
}
