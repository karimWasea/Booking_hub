using BookingHub.BuildingBlocks.Application.Abstractions.Persistence;
using BookingHub.BuildingBlocks.Infrastructure;
using BookingHub.Modules.Booking.Application.Abstractions;
using BookingHub.Modules.Booking.Infrastructure.Data;
using BookingHub.Modules.Booking.Infrastructure.Data.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BookingHub.Modules.Booking.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddBookingInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddModuleDbContext<BookingDbContext>(configuration, BookingDbContext.SchemaName);

        services.AddScoped<IBookingRepository, BookingRepository>();
        services.AddScoped<IRoomInventoryRepository, RoomInventoryRepository>();
        services.AddScoped<IBookingReadRepository, BookingReadRepository>();
        services.AddScoped<IBookingUnitOfWork, BookingUnitOfWork>();
        services.AddKeyedScoped<IUnitOfWork>(
            BookingModuleConstants.ModuleName,
            static (sp, _) => sp.GetRequiredService<IBookingUnitOfWork>());

        return services;
    }
}
