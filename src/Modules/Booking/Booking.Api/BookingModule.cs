using BookingHub.BuildingBlocks.Web.Endpoints;
using BookingHub.Modules.Booking.Application;
using BookingHub.Modules.Booking.Infrastructure;
using BookingHub.Modules.Booking.Infrastructure.Data;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BookingHub.Modules.Booking.Api;

public static class BookingModule
{
    public static IServiceCollection AddBookingModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddBookingApplication(configuration);
        services.AddBookingInfrastructure(configuration);
        services.AddEndpoints(typeof(BookingModule).Assembly);
        services.AddHealthChecks()
            .AddDbContextCheck<BookingDbContext>("postgres-booking", tags: ["ready"]);

        return services;
    }
}
