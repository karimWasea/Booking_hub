using BookingHub.Application.Dtos;
using FluentValidation;

namespace BookingHub.Application.Validators;

public abstract class HotelMutationValidator<T> : AbstractValidator<T>
    where T : HotelMutationRequest
{
    protected HotelMutationValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.City)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.Address)
            .NotEmpty()
            .MaximumLength(300);

        RuleFor(x => x.Stars)
            .InclusiveBetween(1, 5);

        RuleFor(x => x.Description)
            .MaximumLength(2000)
            .When(x => x.Description is not null);
    }
}

public sealed class CreateHotelRequestValidator : HotelMutationValidator<CreateHotelRequest>;

public sealed class UpdateHotelRequestValidator : HotelMutationValidator<UpdateHotelRequest>;

public sealed class CreateRoomTypeRequestValidator : AbstractValidator<CreateRoomTypeRequest>
{
    public CreateRoomTypeRequestValidator()
    {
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

public sealed class ChangeRoomTypePriceRequestValidator : AbstractValidator<ChangeRoomTypePriceRequest>
{
    public ChangeRoomTypePriceRequestValidator()
    {
        RuleFor(x => x.PricePerNight)
            .InclusiveBetween(0.01m, 1_000_000m);
    }
}
