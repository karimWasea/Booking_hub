using BookingHub.BuildingBlocks.Application.Abstractions.Events;
using BookingHub.BuildingBlocks.Infrastructure.Persistence;
using BookingHub.Modules.Booking.Application.Abstractions;

namespace BookingHub.Modules.Booking.Infrastructure.Data;

public sealed class BookingUnitOfWork(
    BookingDbContext dbContext,
    IDomainEventDispatcher domainEventDispatcher)
    : ModuleUnitOfWork<BookingDbContext>(dbContext, domainEventDispatcher), IBookingUnitOfWork;
