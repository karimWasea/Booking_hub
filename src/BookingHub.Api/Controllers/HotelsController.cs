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
}
