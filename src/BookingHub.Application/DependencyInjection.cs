using BookingHub.Application.Configuration;
using BookingHub.Application.Services;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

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
            .ValidateOnStart();

        services.AddScoped<IHotelService, HotelService>();
        services.AddScoped<IBookingService, BookingService>();

        return services;
    }
}
