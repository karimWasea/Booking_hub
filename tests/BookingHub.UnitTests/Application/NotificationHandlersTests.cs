using BookingHub.Application.Abstractions.Notifications;
using BookingHub.Application.Abstractions.Persistence;
using BookingHub.Application.Abstractions.Read;
using BookingHub.Application.Dtos;
using BookingHub.Application.Events;
using BookingHub.Application.Features.Bookings.Events;
using BookingHub.Application.Features.Hotels.Events;
using BookingHub.Domain.Events;
using BookingHub.Domain.Identifiers;
using BookingHub.Domain.Primitives;
using BookingHub.Domain.ValueObjects;
using Mediator;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace BookingHub.UnitTests.Application;

public sealed class NotificationHandlersTests
{
    private static readonly DateTimeOffset FixedNow = new(2027, 1, 10, 12, 0, 0, TimeSpan.Zero);

    // -------------------------------------------------------------------------
    // SendConfirmationEmailHandler
    // -------------------------------------------------------------------------

    [Fact]
    public async Task SendConfirmationEmailHandler_SendsConfirmationEmail_WhenBookingExists()
    {
        BookingNotificationData data = BuildNotificationData();
        FakeBookingReadRepository readRepo = new() { NotificationData = data };
        FakeEmailSender emailSender = new();
        RecordingLogger<SendConfirmationEmailHandler> logger = new();

        SendConfirmationEmailHandler handler = new(readRepo, emailSender, logger);
        BookingCreatedNotification notification = BuildBookingCreatedNotification(data);

        await handler.Handle(notification, CancellationToken.None);

        emailSender.SentEmails.Count.ShouldBe(1);
        SentEmail sent = emailSender.SentEmails[0];
        sent.GuestEmail.ShouldBe(data.GuestEmail);
        sent.GuestName.ShouldBe(data.GuestName);
        sent.HotelName.ShouldBe(data.HotelName);
        sent.RoomTypeName.ShouldBe(data.RoomTypeName);
        sent.CheckIn.ShouldBe(data.CheckIn);
        sent.CheckOut.ShouldBe(data.CheckOut);
        sent.TotalPrice.ShouldBe(data.TotalPrice);
        sent.Currency.ShouldBe(data.Currency);
    }

    [Fact]
    public async Task SendConfirmationEmailHandler_LogsWarningAndSkipsSending_WhenBookingIsMissing()
    {
        FakeBookingReadRepository readRepo = new() { NotificationData = null };
        FakeEmailSender emailSender = new();
        RecordingLogger<SendConfirmationEmailHandler> logger = new();

        SendConfirmationEmailHandler handler = new(readRepo, emailSender, logger);
        BookingCreatedNotification notification = BuildBookingCreatedNotification(BuildNotificationData());

        await handler.Handle(notification, CancellationToken.None);

        emailSender.SentEmails.ShouldBeEmpty();
        logger.Entries.ShouldContain(entry => entry.Level == LogLevel.Warning);
    }

    [Fact]
    public async Task SendConfirmationEmailHandler_SwallowsExceptionsAndLogsError_WhenEmailSenderThrows()
    {
        BookingNotificationData data = BuildNotificationData();
        FakeBookingReadRepository readRepo = new() { NotificationData = data };
        FakeEmailSender emailSender = new() { ExceptionToThrow = new InvalidOperationException("SMTP down") };
        RecordingLogger<SendConfirmationEmailHandler> logger = new();

        SendConfirmationEmailHandler handler = new(readRepo, emailSender, logger);
        BookingCreatedNotification notification = BuildBookingCreatedNotification(data);

        await Should.NotThrowAsync(async () =>
            await handler.Handle(notification, CancellationToken.None));

        logger.Entries.ShouldContain(entry =>
            entry.Level == LogLevel.Error && entry.Exception is InvalidOperationException);
    }

    // -------------------------------------------------------------------------
    // UpdateHotelStatsHandler
    // -------------------------------------------------------------------------

    [Fact]
    public async Task UpdateHotelStatsHandler_IncrementsHotelStatsStore_WhenBookingExists()
    {
        BookingNotificationData data = BuildNotificationData();
        FakeBookingReadRepository readRepo = new() { NotificationData = data };
        FakeHotelStatsStore statsStore = new();
        RecordingLogger<UpdateHotelStatsHandler> logger = new();

        UpdateHotelStatsHandler handler = new(readRepo, statsStore, logger);
        BookingCreatedNotification notification = BuildBookingCreatedNotification(data);

        await handler.Handle(notification, CancellationToken.None);

        statsStore.Increments.Count.ShouldBe(1);
        StatsIncrement increment = statsStore.Increments[0];
        increment.HotelId.ShouldBe(data.HotelId);
        increment.HotelName.ShouldBe(data.HotelName);
        increment.City.ShouldBe(data.HotelCity);
        increment.Revenue.ShouldBe(data.TotalPrice);
        increment.Currency.ShouldBe(data.Currency);
        increment.BookedAtUtc.ShouldBe(FixedNow);
    }

    [Fact]
    public async Task UpdateHotelStatsHandler_LogsWarningAndSkipsUpdate_WhenBookingIsMissing()
    {
        FakeBookingReadRepository readRepo = new() { NotificationData = null };
        FakeHotelStatsStore statsStore = new();
        RecordingLogger<UpdateHotelStatsHandler> logger = new();

        UpdateHotelStatsHandler handler = new(readRepo, statsStore, logger);
        BookingCreatedNotification notification = BuildBookingCreatedNotification(BuildNotificationData());

        await handler.Handle(notification, CancellationToken.None);

        statsStore.Increments.ShouldBeEmpty();
        logger.Entries.ShouldContain(entry => entry.Level == LogLevel.Warning);
    }

    [Fact]
    public async Task UpdateHotelStatsHandler_RunsIndependently_EvenWhenEmailHandlerFails()
    {
        BookingNotificationData data = BuildNotificationData();
        FakeBookingReadRepository readRepo = new() { NotificationData = data };
        FakeEmailSender failingEmailSender = new() { ExceptionToThrow = new TimeoutException("SMTP timeout") };
        FakeHotelStatsStore statsStore = new();

        SendConfirmationEmailHandler emailHandler = new(
            readRepo,
            failingEmailSender,
            new RecordingLogger<SendConfirmationEmailHandler>());
        UpdateHotelStatsHandler statsHandler = new(
            readRepo,
            statsStore,
            new RecordingLogger<UpdateHotelStatsHandler>());

        BookingCreatedNotification notification = BuildBookingCreatedNotification(data);

        await emailHandler.Handle(notification, CancellationToken.None);
        await statsHandler.Handle(notification, CancellationToken.None);

        failingEmailSender.SentEmails.ShouldBeEmpty();
        statsStore.Increments.Count.ShouldBe(1);
        statsStore.Increments[0].HotelId.ShouldBe(data.HotelId);
        statsStore.Increments[0].Revenue.ShouldBe(data.TotalPrice);
    }

    // -------------------------------------------------------------------------
    // MediatorDomainEventDispatcher (all 7 domain events)
    // -------------------------------------------------------------------------

    [Fact]
    public async Task MediatorDomainEventDispatcher_MapsAndPublishesAllSevenDomainEvents()
    {
        RecordingPublisher publisher = new();
        MediatorDomainEventDispatcher dispatcher = new(publisher);

        BookingId bookingId = BookingId.New();
        HotelId hotelId = HotelId.New();
        RoomTypeId roomTypeId = RoomTypeId.New();
        DateRange stay = DateRange.Of(new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 4));

        IDomainEvent[] allEvents =
        [
            new BookingCreatedDomainEvent(Guid.CreateVersion7(), FixedNow, bookingId, roomTypeId, stay, Money.Of(360m)),
            new BookingConfirmedDomainEvent(Guid.CreateVersion7(), FixedNow, bookingId, roomTypeId),
            new BookingCancelledDomainEvent(Guid.CreateVersion7(), FixedNow, bookingId, roomTypeId, Money.Of(120m)),
            new BookingCompletedDomainEvent(Guid.CreateVersion7(), FixedNow, bookingId),
            new HotelCreatedDomainEvent(Guid.CreateVersion7(), FixedNow, hotelId, "Nile Grand", "Cairo"),
            new RoomTypeAddedDomainEvent(Guid.CreateVersion7(), FixedNow, hotelId, roomTypeId, "Deluxe Double", 5),
            new RoomTypePriceChangedDomainEvent(
                Guid.CreateVersion7(),
                FixedNow,
                hotelId,
                roomTypeId,
                Money.Of(150m),
                Money.Of(210m))
        ];

        await dispatcher.DispatchAsync(allEvents, CancellationToken.None);

        publisher.Published.Count.ShouldBe(7);

        BookingCreatedNotification created = publisher.Published[0].ShouldBeOfType<BookingCreatedNotification>();
        created.BookingId.ShouldBe(bookingId.Value);
        created.RoomTypeId.ShouldBe(roomTypeId.Value);
        created.CheckIn.ShouldBe(stay.CheckIn);
        created.CheckOut.ShouldBe(stay.CheckOut);
        created.TotalPrice.ShouldBe(360m);
        created.Currency.ShouldBe("USD");
        created.OccurredAtUtc.ShouldBe(FixedNow);

        BookingConfirmedNotification confirmed = publisher.Published[1].ShouldBeOfType<BookingConfirmedNotification>();
        confirmed.BookingId.ShouldBe(bookingId.Value);
        confirmed.RoomTypeId.ShouldBe(roomTypeId.Value);

        BookingCancelledNotification cancelled = publisher.Published[2].ShouldBeOfType<BookingCancelledNotification>();
        cancelled.BookingId.ShouldBe(bookingId.Value);
        cancelled.RoomTypeId.ShouldBe(roomTypeId.Value);
        cancelled.CancellationFee.ShouldBe(120m);
        cancelled.Currency.ShouldBe("USD");

        BookingCompletedNotification completed = publisher.Published[3].ShouldBeOfType<BookingCompletedNotification>();
        completed.BookingId.ShouldBe(bookingId.Value);

        HotelCreatedNotification hotelCreated = publisher.Published[4].ShouldBeOfType<HotelCreatedNotification>();
        hotelCreated.HotelId.ShouldBe(hotelId.Value);
        hotelCreated.Name.ShouldBe("Nile Grand");
        hotelCreated.City.ShouldBe("Cairo");

        RoomTypeAddedNotification roomTypeAdded = publisher.Published[5].ShouldBeOfType<RoomTypeAddedNotification>();
        roomTypeAdded.HotelId.ShouldBe(hotelId.Value);
        roomTypeAdded.RoomTypeId.ShouldBe(roomTypeId.Value);
        roomTypeAdded.RoomTypeName.ShouldBe("Deluxe Double");
        roomTypeAdded.Count.ShouldBe(5);

        RoomTypePriceChangedNotification priceChanged =
            publisher.Published[6].ShouldBeOfType<RoomTypePriceChangedNotification>();
        priceChanged.HotelId.ShouldBe(hotelId.Value);
        priceChanged.RoomTypeId.ShouldBe(roomTypeId.Value);
        priceChanged.OldPrice.ShouldBe(150m);
        priceChanged.OldCurrency.ShouldBe("USD");
        priceChanged.NewPrice.ShouldBe(210m);
        priceChanged.NewCurrency.ShouldBe("USD");
    }

    [Fact]
    public async Task MediatorDomainEventDispatcher_ThrowsNotSupportedException_ForUnmappedEvent()
    {
        RecordingPublisher publisher = new();
        MediatorDomainEventDispatcher dispatcher = new(publisher);

        await Should.ThrowAsync<NotSupportedException>(() =>
            dispatcher.DispatchAsync([new UnknownDomainEvent(Guid.CreateVersion7(), FixedNow)], CancellationToken.None));
    }

    [Fact]
    public async Task MediatorDomainEventDispatcher_ThrowsArgumentNullException_WhenSequenceIsNull()
    {
        MediatorDomainEventDispatcher dispatcher = new(new RecordingPublisher());

        await Should.ThrowAsync<ArgumentNullException>(() =>
            dispatcher.DispatchAsync(null!, CancellationToken.None));
    }

    [Fact]
    public async Task LifecycleLogHandlers_LogInformationMessagesForAllSevenNotifications()
    {
        RecordingLogger<BookingCreatedLogHandler> createdLogger = new();
        RecordingLogger<BookingConfirmedLogHandler> confirmedLogger = new();
        RecordingLogger<BookingCancelledLogHandler> cancelledLogger = new();
        RecordingLogger<BookingCompletedLogHandler> completedLogger = new();
        RecordingLogger<HotelCreatedLogHandler> hotelLogger = new();
        RecordingLogger<RoomTypeAddedLogHandler> roomTypeAddedLogger = new();
        RecordingLogger<RoomTypePriceChangedLogHandler> priceChangedLogger = new();

        Guid bookingId = Guid.CreateVersion7();
        Guid hotelId = Guid.CreateVersion7();
        Guid roomTypeId = Guid.CreateVersion7();

        await new BookingCreatedLogHandler(createdLogger).Handle(
            new BookingCreatedNotification(
                bookingId,
                roomTypeId,
                new DateOnly(2027, 2, 1),
                new DateOnly(2027, 2, 3),
                250m,
                "USD",
                FixedNow),
            CancellationToken.None);

        await new BookingConfirmedLogHandler(confirmedLogger).Handle(
            new BookingConfirmedNotification(bookingId, roomTypeId, FixedNow),
            CancellationToken.None);

        await new BookingCancelledLogHandler(cancelledLogger).Handle(
            new BookingCancelledNotification(bookingId, roomTypeId, 100m, "USD", FixedNow),
            CancellationToken.None);

        await new BookingCompletedLogHandler(completedLogger).Handle(
            new BookingCompletedNotification(bookingId, FixedNow),
            CancellationToken.None);

        await new HotelCreatedLogHandler(hotelLogger).Handle(
            new HotelCreatedNotification(hotelId, "Nile Grand", "Cairo", FixedNow),
            CancellationToken.None);

        await new RoomTypeAddedLogHandler(roomTypeAddedLogger).Handle(
            new RoomTypeAddedNotification(hotelId, roomTypeId, "Suite", 3, FixedNow),
            CancellationToken.None);

        await new RoomTypePriceChangedLogHandler(priceChangedLogger).Handle(
            new RoomTypePriceChangedNotification(hotelId, roomTypeId, 150m, "USD", 200m, "USD", FixedNow),
            CancellationToken.None);

        createdLogger.Entries.Single().Message.ShouldContain(bookingId.ToString());
        confirmedLogger.Entries.Single().Message.ShouldContain(bookingId.ToString());
        cancelledLogger.Entries.Single().Message.ShouldContain("100");
        completedLogger.Entries.Single().Message.ShouldContain(bookingId.ToString());
        hotelLogger.Entries.Single().Message.ShouldContain("Nile Grand");
        roomTypeAddedLogger.Entries.Single().Message.ShouldContain("Suite");
        priceChangedLogger.Entries.Single().Message.ShouldContain("200");
    }

    // -------------------------------------------------------------------------
    // Helpers & test doubles
    // -------------------------------------------------------------------------

    private static BookingNotificationData BuildNotificationData() =>
        new(
            BookingId: Guid.CreateVersion7(),
            HotelId: Guid.CreateVersion7(),
            HotelName: "Nile Grand",
            HotelCity: "Cairo",
            RoomTypeName: "Deluxe Double",
            GuestName: "Karim Naser",
            GuestEmail: "karim@example.com",
            CheckIn: new DateOnly(2027, 2, 1),
            CheckOut: new DateOnly(2027, 2, 4),
            TotalPrice: 450m,
            Currency: "USD");

    private static BookingCreatedNotification BuildBookingCreatedNotification(BookingNotificationData data) =>
        new(
            data.BookingId,
            Guid.CreateVersion7(),
            data.CheckIn,
            data.CheckOut,
            data.TotalPrice,
            data.Currency,
            FixedNow);

    private sealed record UnknownDomainEvent(Guid EventId, DateTimeOffset OccurredAtUtc) : IDomainEvent;

    private sealed record SentEmail(
        string GuestEmail,
        string GuestName,
        string HotelName,
        string RoomTypeName,
        DateOnly CheckIn,
        DateOnly CheckOut,
        decimal TotalPrice,
        string Currency);

    private sealed record StatsIncrement(
        Guid HotelId,
        string HotelName,
        string City,
        decimal Revenue,
        string Currency,
        DateTimeOffset BookedAtUtc);

    private sealed class FakeBookingReadRepository : IBookingReadRepository
    {
        public BookingNotificationData? NotificationData { get; init; }

        public Task<BookingResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<BookingResponse?>(null);

        public Task<BookingNotificationData?> GetNotificationDataAsync(
            Guid id,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(NotificationData);
    }

    private sealed class FakeEmailSender : IEmailSender
    {
        public Exception? ExceptionToThrow { get; init; }
        public List<SentEmail> SentEmails { get; } = [];

        public Task SendBookingConfirmationAsync(
            string guestEmail,
            string guestName,
            string hotelName,
            string roomTypeName,
            DateOnly checkIn,
            DateOnly checkOut,
            decimal totalPrice,
            string currency,
            CancellationToken cancellationToken = default)
        {
            if (ExceptionToThrow is not null)
            {
                throw ExceptionToThrow;
            }

            SentEmails.Add(new SentEmail(
                guestEmail,
                guestName,
                hotelName,
                roomTypeName,
                checkIn,
                checkOut,
                totalPrice,
                currency));
            return Task.CompletedTask;
        }
    }

    private sealed class FakeHotelStatsStore : IHotelStatsStore
    {
        public List<StatsIncrement> Increments { get; } = [];

        public Task IncrementAsync(
            Guid hotelId,
            string hotelName,
            string city,
            decimal revenue,
            string currency,
            DateTimeOffset bookedAtUtc,
            CancellationToken cancellationToken = default)
        {
            Increments.Add(new StatsIncrement(hotelId, hotelName, city, revenue, currency, bookedAtUtc));
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingPublisher : IPublisher
    {
        public List<INotification> Published { get; } = [];

        public ValueTask Publish<TNotification>(
            TNotification notification,
            CancellationToken cancellationToken = default)
            where TNotification : INotification
        {
            Published.Add(notification);
            return ValueTask.CompletedTask;
        }

        public ValueTask Publish(
            object notification,
            CancellationToken cancellationToken = default)
        {
            if (notification is INotification typed)
            {
                Published.Add(typed);
            }

            return ValueTask.CompletedTask;
        }
    }

    private sealed record LogEntry(LogLevel Level, string Message, Exception? Exception);

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<LogEntry> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Entries.Add(new LogEntry(logLevel, formatter(state, exception), exception));
    }
}
