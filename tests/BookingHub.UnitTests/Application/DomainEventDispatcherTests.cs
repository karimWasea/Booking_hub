using BookingHub.Application.Abstractions.Events;
using BookingHub.Application.Events;
using BookingHub.Domain.Events;
using BookingHub.Domain.Identifiers;
using BookingHub.Domain.Primitives;
using BookingHub.Domain.ValueObjects;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace BookingHub.UnitTests.Application;

public sealed class DomainEventDispatcherTests
{
    private static readonly DateTimeOffset FixedNow = new(2027, 1, 10, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task DispatchAsync_InvokesAllHandlersForEventSequentially()
    {
        List<string> log = [];
        var handler1 = new RecordingHandler<BookingCompletedDomainEvent>(e => log.Add($"h1:{e.BookingId.Value}"));
        var handler2 = new RecordingHandler<BookingCompletedDomainEvent>(e => log.Add($"h2:{e.BookingId.Value}"));

        var provider = new FakeServiceProvider();
        provider.Register<IDomainEventHandler<BookingCompletedDomainEvent>>(handler1, handler2);

        var dispatcher = new DomainEventDispatcher(provider);
        BookingId bookingId = BookingId.New();
        var domainEvent = new BookingCompletedDomainEvent(Guid.CreateVersion7(), FixedNow, bookingId);

        await dispatcher.DispatchAsync([domainEvent], CancellationToken.None);

        log.ShouldBe([$"h1:{bookingId.Value}", $"h2:{bookingId.Value}"]);
    }

    [Fact]
    public async Task DispatchAsync_RoutesMultipleEventTypes_ToMatchingHandlersOnly()
    {
        List<string> calls = [];
        var bookingHandler = new RecordingHandler<BookingConfirmedDomainEvent>(_ => calls.Add("confirmed"));
        var hotelHandler = new RecordingHandler<HotelCreatedDomainEvent>(_ => calls.Add("hotel"));

        var provider = new FakeServiceProvider();
        provider.Register<IDomainEventHandler<BookingConfirmedDomainEvent>>(bookingHandler);
        provider.Register<IDomainEventHandler<HotelCreatedDomainEvent>>(hotelHandler);

        var dispatcher = new DomainEventDispatcher(provider);
        IDomainEvent[] events =
        [
            new HotelCreatedDomainEvent(Guid.CreateVersion7(), FixedNow, HotelId.New(), "Nile Grand", "Cairo"),
            new BookingConfirmedDomainEvent(Guid.CreateVersion7(), FixedNow, BookingId.New(), RoomTypeId.New())
        ];

        await dispatcher.DispatchAsync(events, CancellationToken.None);

        calls.ShouldBe(["hotel", "confirmed"]);
    }

    [Fact]
    public async Task DispatchAsync_CompletesCleanly_WhenNoHandlersRegistered()
    {
        var dispatcher = new DomainEventDispatcher(new FakeServiceProvider());
        var domainEvent = new BookingCompletedDomainEvent(Guid.CreateVersion7(), FixedNow, BookingId.New());

        await Should.NotThrowAsync(() => dispatcher.DispatchAsync([domainEvent], CancellationToken.None));
    }

    [Fact]
    public async Task BookingDomainEventHandlers_LogInformationMessages()
    {
        var createdLogger = new ListLogger<BookingCreatedDomainEventHandler>();
        var confirmedLogger = new ListLogger<BookingConfirmedDomainEventHandler>();
        var cancelledLogger = new ListLogger<BookingCancelledDomainEventHandler>();
        var completedLogger = new ListLogger<BookingCompletedDomainEventHandler>();
        var hotelLogger = new ListLogger<HotelCreatedDomainEventHandler>();

        BookingId bookingId = BookingId.New();
        RoomTypeId roomTypeId = RoomTypeId.New();
        HotelId hotelId = HotelId.New();

        await new BookingCreatedDomainEventHandler(createdLogger).HandleAsync(
            new BookingCreatedDomainEvent(
                Guid.CreateVersion7(),
                FixedNow,
                bookingId,
                roomTypeId,
                DateRange.Of(new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 3)),
                Money.Of(250m)),
            CancellationToken.None);

        await new BookingConfirmedDomainEventHandler(confirmedLogger).HandleAsync(
            new BookingConfirmedDomainEvent(Guid.CreateVersion7(), FixedNow, bookingId, roomTypeId),
            CancellationToken.None);

        await new BookingCancelledDomainEventHandler(cancelledLogger).HandleAsync(
            new BookingCancelledDomainEvent(Guid.CreateVersion7(), FixedNow, bookingId, roomTypeId, Money.Of(100m)),
            CancellationToken.None);

        await new BookingCompletedDomainEventHandler(completedLogger).HandleAsync(
            new BookingCompletedDomainEvent(Guid.CreateVersion7(), FixedNow, bookingId),
            CancellationToken.None);

        await new HotelCreatedDomainEventHandler(hotelLogger).HandleAsync(
            new HotelCreatedDomainEvent(Guid.CreateVersion7(), FixedNow, hotelId, "Nile Grand", "Cairo"),
            CancellationToken.None);

        createdLogger.Messages.Single().ShouldContain(bookingId.Value.ToString());
        createdLogger.Messages.Single().ShouldContain("250");
        createdLogger.Messages.Single().ShouldContain("USD");
        confirmedLogger.Messages.Single().ShouldContain(bookingId.Value.ToString());
        cancelledLogger.Messages.Single().ShouldContain("100");
        completedLogger.Messages.Single().ShouldContain(bookingId.Value.ToString());
        hotelLogger.Messages.Single().ShouldContain("Nile Grand");
    }

    private sealed class RecordingHandler<TEvent>(Action<TEvent> onHandle) : IDomainEventHandler<TEvent>
        where TEvent : IDomainEvent
    {
        public Task HandleAsync(TEvent domainEvent, CancellationToken cancellationToken)
        {
            onHandle(domainEvent);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeServiceProvider : IServiceProvider
    {
        private readonly Dictionary<Type, object> _services = [];

        public void Register<TService>(params TService[] instances) =>
            _services[typeof(IEnumerable<TService>)] = instances;

        public object? GetService(Type serviceType) =>
            _services.TryGetValue(serviceType, out object? service) ? service : null;
    }

    private sealed class ListLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Messages.Add(formatter(state, exception));
    }
}
