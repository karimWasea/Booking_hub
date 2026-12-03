using BookingHub.BuildingBlocks.Application.Abstractions.Persistence;
using BookingHub.Modules.Booking.Contracts.Events;
using BookingHub.Modules.Notifications.Application.Abstractions;
using BookingHub.Modules.Notifications.Application.Consumers;
using BookingHub.Modules.Notifications.Contracts;
using BookingHub.Modules.Notifications.Domain.Entities;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace Notifications.UnitTests;

public sealed class NotificationsModuleUnitTests
{
    private sealed class FakeEmailSender(bool shouldThrow = false) : IEmailSender
    {
        public List<string> ConfirmationsSent { get; } = [];
        public List<string> CancellationsSent { get; } = [];

        public Task SendBookingConfirmationAsync(string recipientEmail, string guestName, string hotelName, string roomTypeName, DateOnly checkIn, DateOnly checkOut, decimal totalPrice, string currency, CancellationToken cancellationToken = default)
        {
            if (shouldThrow)
            {
                throw new InvalidOperationException("SMTP down");
            }

            ConfirmationsSent.Add(recipientEmail);
            return Task.CompletedTask;
        }

        public Task SendBookingCancellationAsync(string recipientEmail, string guestName, string hotelName, string roomTypeName, decimal cancellationFee, string currency, CancellationToken cancellationToken = default)
        {
            if (shouldThrow)
            {
                throw new InvalidOperationException("SMTP down");
            }

            CancellationsSent.Add(recipientEmail);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeDeliveryRepository : INotificationDeliveryRepository
    {
        public List<NotificationDelivery> Saved { get; } = [];

        public Task AddAsync(NotificationDelivery delivery, CancellationToken cancellationToken = default)
        {
            Saved.Add(delivery);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<NotificationDeliveryDto>> GetByBookingIdAsync(Guid bookingId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<NotificationDeliveryDto>>([]);
    }

    private sealed class FakeNotificationsUow : INotificationsUnitOfWork
    {
        public int SaveCount { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCount++;
            return Task.FromResult(1);
        }

        public Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    [Fact]
    public async Task BookingCreated_SendsEmailAndPersistsDelivery()
    {
        FakeEmailSender emailSender = new();
        FakeDeliveryRepository repo = new();
        FakeNotificationsUow uow = new();
        BookingNotificationsConsumer consumer = new(
            emailSender, repo, uow, TimeProvider.System, NullLogger<BookingNotificationsConsumer>.Instance);

        Guid bookingId = Guid.CreateVersion7();
        await consumer.HandleAsync(new BookingCreatedIntegrationEvent(
            Guid.CreateVersion7(), DateTimeOffset.UtcNow, bookingId,
            Guid.CreateVersion7(), "Nile Palace", "Cairo", Guid.CreateVersion7(), "Double",
            "Alice", "alice@example.com", new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 17), 450m, "USD"));

        emailSender.ConfirmationsSent.ShouldBe(["alice@example.com"]);
        repo.Saved.ShouldHaveSingleItem().BookingId.ShouldBe(bookingId);
        repo.Saved[0].NotificationType.ShouldBe("BookingConfirmation");
        uow.SaveCount.ShouldBe(1);
    }

    [Fact]
    public async Task EmailFailure_IsSwallowedAndLoggedWithoutThrowing()
    {
        FakeEmailSender emailSender = new(shouldThrow: true);
        FakeDeliveryRepository repo = new();
        FakeNotificationsUow uow = new();
        BookingNotificationsConsumer consumer = new(
            emailSender, repo, uow, TimeProvider.System, NullLogger<BookingNotificationsConsumer>.Instance);

        await Should.NotThrowAsync(() => consumer.HandleAsync(new BookingCreatedIntegrationEvent(
            Guid.CreateVersion7(), DateTimeOffset.UtcNow, Guid.CreateVersion7(),
            Guid.CreateVersion7(), "Nile Palace", "Cairo", Guid.CreateVersion7(), "Double",
            "Alice", "alice@example.com", new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 17), 450m, "USD")));

        repo.Saved.ShouldBeEmpty();
        uow.SaveCount.ShouldBe(0);
    }
}
