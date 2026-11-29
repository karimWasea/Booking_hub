using FluentValidation;

namespace BookingHub.Application.Features.Hotels.ChangeRoomTypePrice;

public sealed class ChangeRoomTypePriceCommandValidator : AbstractValidator<ChangeRoomTypePriceCommand>
{
    public ChangeRoomTypePriceCommandValidator()
    {
        RuleFor(x => x.HotelId).NotEmpty();
        RuleFor(x => x.RoomTypeId).NotEmpty();

        RuleFor(x => x.PricePerNight)
            .InclusiveBetween(0.01m, 1_000_000m);
    }
}
