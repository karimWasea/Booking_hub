using FluentValidation;

namespace BookingHub.Application.Features.Hotels.GetRoomTypes;

public sealed class GetRoomTypesQueryValidator : AbstractValidator<GetRoomTypesQuery>
{
    public GetRoomTypesQueryValidator()
    {
        RuleFor(x => x.HotelId).NotEmpty();
    }
}
