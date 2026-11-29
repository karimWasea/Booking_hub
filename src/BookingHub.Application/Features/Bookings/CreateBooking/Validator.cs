using FluentValidation;

namespace BookingHub.Application.Features.Bookings.CreateBooking;

public sealed class CreateBookingCommandValidator : AbstractValidator<CreateBookingCommand>
{
    public CreateBookingCommandValidator(TimeProvider timeProvider)
    {
        RuleFor(x => x.RoomTypeId)
            .NotEmpty();

        RuleFor(x => x.GuestName)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.GuestEmail)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(254);

        RuleFor(x => x.CheckIn)
            .Must(checkIn => checkIn >= DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime))
            .WithMessage("Check-in date cannot be in the past.");

        RuleFor(x => x.CheckOut)
            .GreaterThan(x => x.CheckIn)
            .WithMessage("Check-out date must be after check-in date.");

        RuleFor(x => x.Guests)
            .InclusiveBetween(1, 20);
    }
}
