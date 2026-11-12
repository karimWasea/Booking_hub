using BookingHub.Api.Data;
using BookingHub.Api.Dtos;
using BookingHub.Api.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BookingHub.Api.Controllers;

[ApiController]
[Route("hotels")]
public class HotelsController(AppDbContext dbContext) : ControllerBase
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
