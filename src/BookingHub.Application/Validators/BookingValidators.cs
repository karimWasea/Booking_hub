using BookingHub.Application.Dtos;
using FluentValidation;

namespace BookingHub.Application.Validators;

public sealed class SearchHotelsRequestValidator : AbstractValidator<SearchHotelsRequest>
{
    public SearchHotelsRequestValidator(TimeProvider timeProvider)
    {
        RuleFor(x => x.City)
            .MaximumLength(100)
            .When(x => x.City is not null);

        RuleFor(x => x)
            .Must(x => x.CheckIn.HasValue == x.CheckOut.HasValue)
            .WithName(nameof(SearchHotelsRequest.CheckIn))
            .WithMessage("Both checkIn and checkOut must be provided together.");

        When(x => x.CheckIn.HasValue && x.CheckOut.HasValue, () =>
        {
            RuleFor(x => x.CheckIn!.Value)
                .Must(checkIn => checkIn >= DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime))
                .WithName(nameof(SearchHotelsRequest.CheckIn))
                .WithMessage("Check-in date cannot be in the past.");

            RuleFor(x => x.CheckOut!.Value)
                .GreaterThan(x => x.CheckIn!.Value)
                .WithName(nameof(SearchHotelsRequest.CheckOut))
                .WithMessage("Check-out date must be after check-in date.");
        });

        RuleFor(x => x.Guests)
            .InclusiveBetween(1, 20)
            .When(x => x.Guests.HasValue);

        RuleFor(x => x.Page)
            .GreaterThanOrEqualTo(1)
            .When(x => x.Page.HasValue);

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 100)
            .When(x => x.PageSize.HasValue);
    }
}

public sealed class CreateBookingRequestValidator : AbstractValidator<CreateBookingRequest>
{
    public CreateBookingRequestValidator(TimeProvider timeProvider)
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
