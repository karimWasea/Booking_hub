using BookingHub.Api.Extensions;
using BookingHub.Application.Dtos;
using BookingHub.Application.Services;
using BookingHub.Domain.Primitives;
using Microsoft.AspNetCore.Mvc;

namespace BookingHub.Api.Controllers;

[ApiController]
[Route("hotels")]
public class HotelsController(IHotelService hotelService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<HotelResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<HotelResponse>>> GetAll(CancellationToken cancellationToken)
    {
        IReadOnlyList<HotelResponse> hotels = await hotelService.GetAllAsync(cancellationToken);
        return Ok(hotels);
    }

    [HttpGet("search")]
    [ProducesResponseType<PagedResponse<HotelSearchItemResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResponse<HotelSearchItemResponse>>> Search(
        [FromQuery] SearchHotelsRequest request,
        CancellationToken cancellationToken)
    {
        PagedResponse<HotelSearchItemResponse> result =
            await hotelService.SearchAsync(request, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<HotelResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<HotelResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        Result<HotelResponse> result = await hotelService.GetByIdAsync(id, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error!.ToActionResult(this);
    }

    [HttpPost]
    [ProducesResponseType<HotelResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<HotelResponse>> Create(
        CreateHotelRequest request,
        CancellationToken cancellationToken)
    {
        Result<HotelResponse> result = await hotelService.CreateAsync(request, cancellationToken);
        if (!result.IsSuccess)
        {
            return result.Error!.ToActionResult(this);
        }

        return CreatedAtAction(nameof(GetById), new { id = result.Value!.Id }, result.Value);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<HotelResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<HotelResponse>> Update(
        Guid id,
        UpdateHotelRequest request,
        CancellationToken cancellationToken)
    {
        Result<HotelResponse> result = await hotelService.UpdateAsync(id, request, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error!.ToActionResult(this);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        Result result = await hotelService.DeleteAsync(id, cancellationToken);
        return result.IsSuccess ? NoContent() : result.Error!.ToActionResult(this);
    }

    [HttpGet("{id:guid}/room-types")]
    [ProducesResponseType<IReadOnlyList<RoomTypeResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<RoomTypeResponse>>> GetRoomTypes(
        Guid id,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<RoomTypeResponse>> result =
            await hotelService.GetRoomTypesAsync(id, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error!.ToActionResult(this);
    }

    [HttpPost("{id:guid}/room-types")]
    [ProducesResponseType<RoomTypeResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RoomTypeResponse>> CreateRoomType(
        Guid id,
        CreateRoomTypeRequest request,
        CancellationToken cancellationToken)
    {
        Result<RoomTypeResponse> result =
            await hotelService.CreateRoomTypeAsync(id, request, cancellationToken);

        if (!result.IsSuccess)
        {
            return result.Error!.ToActionResult(this);
        }

        return CreatedAtAction(nameof(GetRoomTypes), new { id }, result.Value!);
    }

    [HttpPatch("{id:guid}/room-types/{roomTypeId:guid}/price")]
    [ProducesResponseType<RoomTypeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RoomTypeResponse>> ChangeRoomTypePrice(
        Guid id,
        Guid roomTypeId,
        ChangeRoomTypePriceRequest request,
        CancellationToken cancellationToken)
    {
        Result<RoomTypeResponse> result =
            await hotelService.ChangeRoomTypePriceAsync(id, roomTypeId, request, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : result.Error!.ToActionResult(this);
    }
}
