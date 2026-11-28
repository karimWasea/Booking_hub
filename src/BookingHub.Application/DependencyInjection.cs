using BookingHub.Application.Abstractions.Events;
using BookingHub.Application.Configuration;
using BookingHub.Application.Events;
using BookingHub.Application.Services;
using BookingHub.Domain.Events;
using BookingHub.Domain.Policies;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BookingHub.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

        services.AddOptions<BookingOptions>()
            .Bind(configuration.GetSection(BookingOptions.SectionName))
            .Validate(
                options => options.MaxNights is >= 1 and <= 365,
                "Booking:MaxNights must be between 1 and 365.")
            .Validate(
                options => options.CancellationHours is >= 0 and <= 720,
                "Booking:CancellationHours must be between 0 and 720.")
            .Validate(
                options => options.FreeCancellationHours is >= 0 and <= 720,
                "Booking:FreeCancellationHours must be between 0 and 720.")
            .ValidateOnStart();

        services.AddSingleton<IPricingPolicy, WeekendPricingPolicy>();
        services.AddSingleton<ICancellationPolicy>(sp =>
        {
            BookingOptions opts = sp.GetRequiredService<IOptions<BookingOptions>>().Value;
            return new StandardCancellationPolicy(opts.FreeCancellationHours, opts.CancellationHours);
        });

        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
        services.AddScoped<IDomainEventHandler<BookingCreatedDomainEvent>, BookingCreatedDomainEventHandler>();
        services.AddScoped<IDomainEventHandler<BookingConfirmedDomainEvent>, BookingConfirmedDomainEventHandler>();
        services.AddScoped<IDomainEventHandler<BookingCancelledDomainEvent>, BookingCancelledDomainEventHandler>();
        services.AddScoped<IDomainEventHandler<BookingCompletedDomainEvent>, BookingCompletedDomainEventHandler>();
        services.AddScoped<IDomainEventHandler<HotelCreatedDomainEvent>, HotelCreatedDomainEventHandler>();

        services.AddScoped<IHotelService, HotelService>();
        services.AddScoped<IBookingService, BookingService>();

        return services;
    }
}
