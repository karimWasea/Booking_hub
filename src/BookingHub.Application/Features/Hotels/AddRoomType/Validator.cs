using FluentValidation;

namespace BookingHub.Application.Features.Hotels.AddRoomType;

public sealed class AddRoomTypeCommandValidator : AbstractValidator<AddRoomTypeCommand>
{
    public AddRoomTypeCommandValidator()
    {
        RuleFor(x => x.HotelId).NotEmpty();

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.Capacity)
            .InclusiveBetween(1, 20);

        RuleFor(x => x.PricePerNight)
            .InclusiveBetween(0.01m, 1_000_000m);

        RuleFor(x => x.Count)
            .InclusiveBetween(1, 10_000);
    }
}
