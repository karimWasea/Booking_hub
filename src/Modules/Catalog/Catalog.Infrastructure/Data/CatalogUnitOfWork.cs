using BookingHub.BuildingBlocks.Application.Abstractions.Events;
using BookingHub.BuildingBlocks.Infrastructure.Persistence;
using BookingHub.Modules.Catalog.Application.Abstractions;

namespace BookingHub.Modules.Catalog.Infrastructure.Data;

public sealed class CatalogUnitOfWork(
    CatalogDbContext dbContext,
    IDomainEventDispatcher domainEventDispatcher)
    : ModuleUnitOfWork<CatalogDbContext>(dbContext, domainEventDispatcher), ICatalogUnitOfWork;
