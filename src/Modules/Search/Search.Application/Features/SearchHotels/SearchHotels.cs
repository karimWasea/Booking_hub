using BookingHub.BuildingBlocks.Application.Abstractions.Security;
using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.Modules.Search.Application.Abstractions;
using BookingHub.Modules.Search.Contracts.Dtos;
using BookingHub.Modules.Tenants.Contracts;
using FluentValidation;
using Mediator;

namespace BookingHub.Modules.Search.Application.Features.SearchHotels;

public sealed record SearchHotelsQuery(
    string? City,
    DateOnly? CheckIn,
    DateOnly? CheckOut,
    int? Guests,
    int? Page,
    int? PageSize) : IQuery<Result<PagedResponse<HotelSearchItemResponse>>>;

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

public sealed class SearchHotelsQueryHandler(
    ISearchReadRepository searchRepository,
    ITenantContext tenantContext,
    ITenantSettingsApi tenantSettingsApi)
    : IQueryHandler<SearchHotelsQuery, Result<PagedResponse<HotelSearchItemResponse>>>
{
    public async ValueTask<Result<PagedResponse<HotelSearchItemResponse>>> Handle(
        SearchHotelsQuery query,
        CancellationToken cancellationToken)
    {
        PagedResponse<HotelSearchItemResponse> response = await searchRepository.SearchAsync(
            new SearchHotelsRequest
            {
                City = query.City,
                CheckIn = query.CheckIn,
                CheckOut = query.CheckOut,
                Guests = query.Guests,
                Page = query.Page,
                PageSize = query.PageSize
            },
            cancellationToken);

        // T59: Apply per-tenant markup % (and currency) when the caller belongs to a tenant.
        if (tenantContext.HasTenant && response.Items.Count > 0)
        {
            TenantSettingsDto? settings = await tenantSettingsApi.GetSettingsAsync(
                tenantContext.TenantId!.Value,
                cancellationToken);

            if (settings is not null && (settings.MarkupPercent > 0m || !string.Equals(settings.Currency, "USD", StringComparison.OrdinalIgnoreCase)))
            {
                decimal multiplier = 1m + (settings.MarkupPercent / 100m);
                List<HotelSearchItemResponse> adjustedItems = response.Items
                    .Select(hotel => hotel with
                    {
                        RoomTypes = hotel.RoomTypes
                            .Select(rt => rt with
                            {
                                PricePerNight = decimal.Round(rt.PricePerNight * multiplier, 2, MidpointRounding.AwayFromZero),
                                TotalPrice = rt.TotalPrice.HasValue
                                    ? decimal.Round(rt.TotalPrice.Value * multiplier, 2, MidpointRounding.AwayFromZero)
                                    : null,
                                Currency = settings.Currency
                            })
                            .ToList()
                    })
                    .ToList();

                response = response with { Items = adjustedItems };
            }
        }

        return Result<PagedResponse<HotelSearchItemResponse>>.Success(response);
    }
}
