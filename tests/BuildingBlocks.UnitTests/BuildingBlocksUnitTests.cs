using BookingHub.BuildingBlocks.Application.Abstractions.Messaging;
using BookingHub.BuildingBlocks.Application.Abstractions.Persistence;
using BookingHub.BuildingBlocks.Application.Common.Behaviors;
using BookingHub.BuildingBlocks.Application.Common.Caching;
using BookingHub.BuildingBlocks.Application.MiniMediator;
using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.BuildingBlocks.Infrastructure.Messaging;
using FluentValidation;
using Mediator;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace BuildingBlocks.UnitTests;

public sealed class BuildingBlocksUnitTests
{
    private sealed class TestEntity(Guid id) : Entity<Guid>(id);

    private sealed class TestAggregate(Guid id) : AggregateRoot<Guid>(id)
    {
        public void Emit(IDomainEvent evt) => RaiseDomainEvent(evt);
    }

    private sealed record DummyDomainEvent(Guid EventId, DateTimeOffset OccurredAtUtc) : IDomainEvent;

    private sealed record PingRequest(string Value) : BookingHub.BuildingBlocks.Application.MiniMediator.IRequest<string>;

    private sealed class PingHandler : BookingHub.BuildingBlocks.Application.MiniMediator.IRequestHandler<PingRequest, string>
    {
        public Task<string> Handle(PingRequest request, CancellationToken cancellationToken) =>
            Task.FromResult($"pong:{request.Value}");
    }

    private sealed record SampleCommand(string Name) : ICommand<Result<string>>, IModuleCommand
    {
        public string ModuleName => "Sample";
    }

    private sealed class SampleCommandValidator : AbstractValidator<SampleCommand>
    {
        public SampleCommandValidator()
        {
            RuleFor(x => x.Name).NotEmpty();
        }
    }

    private sealed record SampleCacheQuery(string Key) : IQuery<Result<SamplePayload>>, ICacheableQuery
    {
        public string CacheKey => Key;
    }

    private sealed record SamplePayload(string Value);

    private sealed record SampleIntegrationEvent(Guid EventId, DateTimeOffset OccurredAtUtc, string Data)
        : IIntegrationEvent;

    private sealed class RecordingEventHandler : IIntegrationEventHandler<SampleIntegrationEvent>
    {
        public List<SampleIntegrationEvent> Received { get; } = [];

        public Task HandleAsync(SampleIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
        {
            Received.Add(integrationEvent);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int BeginCount { get; private set; }
        public int CommitCount { get; private set; }
        public int RollbackCount { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);

        public Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default)
        {
            BeginCount++;
            return Task.FromResult<IUnitOfWorkTransaction>(new FakeTransaction(this));
        }

        private sealed class FakeTransaction(FakeUnitOfWork owner) : IUnitOfWorkTransaction
        {
            public Task CommitAsync(CancellationToken cancellationToken = default)
            {
                owner.CommitCount++;
                return Task.CompletedTask;
            }

            public Task RollbackAsync(CancellationToken cancellationToken = default)
            {
                owner.RollbackCount++;
                return Task.CompletedTask;
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    private sealed class FakeUnitOfWorkResolver(string moduleName, IUnitOfWork uow) : IUnitOfWorkResolver
    {
        public IUnitOfWork? Resolve(string name) => name == moduleName ? uow : null;
    }

    [Fact]
    public void EntityEquality_ComparesByIdAndType()
    {
        Guid id = Guid.NewGuid();
        TestEntity a = new(id);
        TestEntity b = new(id);
        TestEntity c = new(Guid.NewGuid());

        (a == b).ShouldBeTrue();
        (a != c).ShouldBeTrue();
        a.GetHashCode().ShouldBe(b.GetHashCode());
    }

    [Fact]
    public void AggregateRoot_RaisesAndClearsDomainEvents()
    {
        TestAggregate aggregate = new(Guid.NewGuid());
        aggregate.Emit(new DummyDomainEvent(Guid.NewGuid(), DateTimeOffset.UtcNow));

        aggregate.DomainEvents.Count.ShouldBe(1);
        aggregate.ClearDomainEvents();
        aggregate.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public async Task MiniMediator_DiscoversAndInvokesHandler()
    {
        ServiceCollection services = new();
        services.AddMiniMediator(typeof(BuildingBlocksUnitTests).Assembly);
        using ServiceProvider provider = services.BuildServiceProvider();

        BookingHub.BuildingBlocks.Application.MiniMediator.ISender sender =
            provider.GetRequiredService<BookingHub.BuildingBlocks.Application.MiniMediator.ISender>();

        string result = await sender.Send(new PingRequest("v5"));
        result.ShouldBe("pong:v5");
    }

    [Fact]
    public async Task ValidationBehavior_ShortCircuitsInvalidRequests()
    {
        ServiceCollection services = new();
        services.AddTransient<IValidator<SampleCommand>, SampleCommandValidator>();
        using ServiceProvider provider = services.BuildServiceProvider();

        ValidationBehavior<SampleCommand, Result<string>> behavior = new(provider);
        bool handlerInvoked = false;

        Result<string> result = await behavior.Handle(
            new SampleCommand(string.Empty),
            (_, _) =>
            {
                handlerInvoked = true;
                return ValueTask.FromResult(Result<string>.Success("ok"));
            },
            CancellationToken.None);

        handlerInvoked.ShouldBeFalse();
        result.IsFailure.ShouldBeTrue();
        result.Error!.Type.ShouldBe(ErrorType.Validation);
        result.Error.Code.ShouldBe("Validation.Failed");
    }

    [Fact]
    public async Task TransactionBehavior_CommitsOnSuccess_AndRollsBackOnFailure()
    {
        FakeUnitOfWork uow = new();
        TransactionBehavior<SampleCommand, Result<string>> behavior = new(new FakeUnitOfWorkResolver("Sample", uow));

        Result<string> ok = await behavior.Handle(
            new SampleCommand("Valid"),
            (_, _) => ValueTask.FromResult(Result<string>.Success("done")),
            CancellationToken.None);

        ok.IsSuccess.ShouldBeTrue();
        uow.BeginCount.ShouldBe(1);
        uow.CommitCount.ShouldBe(1);
        uow.RollbackCount.ShouldBe(0);

        Result<string> fail = await behavior.Handle(
            new SampleCommand("Valid"),
            (_, _) => ValueTask.FromResult(Result<string>.Failure(Error.Conflict("Test.Conflict", "Conflict", "Nope"))),
            CancellationToken.None);

        fail.IsFailure.ShouldBeTrue();
        uow.BeginCount.ShouldBe(2);
        uow.CommitCount.ShouldBe(1);
        uow.RollbackCount.ShouldBe(1);
    }

    [Fact]
    public async Task CachingBehavior_CachesSuccesses_AndSkipsFailures()
    {
        ServiceCollection services = new();
        services.AddHybridCache();
        using ServiceProvider provider = services.BuildServiceProvider();
        HybridCache cache = provider.GetRequiredService<HybridCache>();

        CachingBehavior<SampleCacheQuery, Result<SamplePayload>> behavior = new(cache);
        int invocations = 0;

        Result<SamplePayload> first = await behavior.Handle(
            new SampleCacheQuery("test:key:1"),
            (_, _) =>
            {
                invocations++;
                return ValueTask.FromResult(Result<SamplePayload>.Success(new SamplePayload("hello")));
            },
            CancellationToken.None);

        Result<SamplePayload> second = await behavior.Handle(
            new SampleCacheQuery("test:key:1"),
            (_, _) =>
            {
                invocations++;
                return ValueTask.FromResult(Result<SamplePayload>.Success(new SamplePayload("should-not-run")));
            },
            CancellationToken.None);

        invocations.ShouldBe(1);
        first.Value!.Value.ShouldBe("hello");
        second.Value!.Value.ShouldBe("hello");

        int failCalls = 0;
        Result<SamplePayload> f1 = await behavior.Handle(
            new SampleCacheQuery("test:key:missing"),
            (_, _) =>
            {
                failCalls++;
                return ValueTask.FromResult(Result<SamplePayload>.Failure(Error.NotFound("Missing", "Missing", "Not found")));
            },
            CancellationToken.None);
        Result<SamplePayload> f2 = await behavior.Handle(
            new SampleCacheQuery("test:key:missing"),
            (_, _) =>
            {
                failCalls++;
                return ValueTask.FromResult(Result<SamplePayload>.Failure(Error.NotFound("Missing", "Missing", "Not found")));
            },
            CancellationToken.None);

        f1.IsFailure.ShouldBeTrue();
        f2.IsFailure.ShouldBeTrue();
        failCalls.ShouldBe(2);
    }

    [Fact]
    public async Task InMemoryEventBus_DispatchesToAllRegisteredHandlers()
    {
        RecordingEventHandler handler1 = new();
        RecordingEventHandler handler2 = new();

        ServiceCollection services = new();
        services.AddSingleton<IIntegrationEventHandler<SampleIntegrationEvent>>(handler1);
        services.AddSingleton<IIntegrationEventHandler<SampleIntegrationEvent>>(handler2);
        using ServiceProvider provider = services.BuildServiceProvider();

        InMemoryEventBus bus = new(provider, NullLogger<InMemoryEventBus>.Instance);
        SampleIntegrationEvent evt = new(Guid.CreateVersion7(), DateTimeOffset.UtcNow, "payload");

        await bus.PublishAsync(evt);

        handler1.Received.ShouldHaveSingleItem().ShouldBe(evt);
        handler2.Received.ShouldHaveSingleItem().ShouldBe(evt);
    }
}
