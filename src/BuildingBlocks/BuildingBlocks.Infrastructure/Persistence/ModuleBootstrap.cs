using BookingHub.BuildingBlocks.Application.Abstractions.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BookingHub.BuildingBlocks.Infrastructure.Persistence;

public sealed class KeyedUnitOfWorkResolver(IServiceProvider serviceProvider) : IUnitOfWorkResolver
{
    public IUnitOfWork? Resolve(string moduleName) =>
        serviceProvider.GetKeyedService<IUnitOfWork>(moduleName);
}

public interface IModuleMigrationRunner
{
    string ModuleName { get; }

    Task MigrateAsync(CancellationToken cancellationToken = default);
}

public sealed class ModuleMigrationRunner<TDbContext>(TDbContext dbContext) : IModuleMigrationRunner
    where TDbContext : DbContext
{
    public string ModuleName => typeof(TDbContext).Name;

    public Task MigrateAsync(CancellationToken cancellationToken = default) =>
        dbContext.Database.MigrateAsync(cancellationToken);
}

public interface IModuleDataSeeder
{
    int Order { get; }

    Task SeedAsync(CancellationToken cancellationToken = default);
}
