using FluentValidation;

namespace BookingHub.Application.Features.Hotels.GetHotelById;

public sealed class GetHotelByIdQueryValidator : AbstractValidator<GetHotelByIdQuery>
{
    public GetHotelByIdQueryValidator()
    {
        RuleFor(x => x.HotelId).NotEmpty();
    }
}
