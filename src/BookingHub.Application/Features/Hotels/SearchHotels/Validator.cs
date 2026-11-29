using FluentValidation;

namespace BookingHub.Application.Features.Hotels.SearchHotels;

public sealed class SearchHotelsQueryValidator : AbstractValidator<SearchHotelsQuery>
{
    public SearchHotelsQueryValidator(TimeProvider timeProvider)
    {
        RuleFor(x => x.City)
            .MaximumLength(100)
            .When(x => x.City is not null);

        RuleFor(x => x)
            .Must(x => x.CheckIn.HasValue == x.CheckOut.HasValue)
            .OverridePropertyName(nameof(SearchHotelsQuery.CheckIn))
            .WithMessage("Both checkIn and checkOut must be provided together.");

        When(x => x.CheckIn.HasValue && x.CheckOut.HasValue, () =>
        {
            RuleFor(x => x.CheckIn)
                .Must(checkIn => checkIn!.Value >= DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime))
                .WithMessage("Check-in date cannot be in the past.");

            RuleFor(x => x.CheckOut)
                .Must((query, checkOut) => checkOut!.Value > query.CheckIn!.Value)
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
