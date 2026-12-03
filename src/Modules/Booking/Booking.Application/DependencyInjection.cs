using BookingHub.BuildingBlocks.Application.Abstractions.Events;
using BookingHub.Modules.Booking.Application.Configuration;
using BookingHub.Modules.Booking.Application.Events;
using BookingHub.Modules.Booking.Application.Services;
using BookingHub.Modules.Booking.Contracts;
using BookingHub.Modules.Booking.Domain.Policies;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BookingHub.Modules.Booking.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddBookingApplication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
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

        services.AddScoped<IBookingApi, BookingApi>();
        services.AddSingleton<IDomainEventMapper, BookingDomainEventMapper>();

        return services;
    }
}
