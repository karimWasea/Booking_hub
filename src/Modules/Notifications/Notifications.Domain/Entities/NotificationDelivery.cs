using BookingHub.BuildingBlocks.Domain.Primitives;

namespace BookingHub.Modules.Notifications.Domain.Entities;

public sealed class NotificationDelivery : Entity<Guid>, ITenantOwned
{
    public const int MaxRecipientLength = 254;
    public const int MaxTypeLength = 60;
    public const int MaxSubjectLength = 300;
    public const int MaxStatusLength = 30;

    private NotificationDelivery()
    {
    }

    private NotificationDelivery(
        Guid id,
        Guid bookingId,
        string recipientEmail,
        string notificationType,
        string subject,
        string body,
        string status,
        DateTimeOffset sentAtUtc)
        : base(id)
    {
        BookingId = bookingId;
        RecipientEmail = recipientEmail;
        NotificationType = notificationType;
        Subject = subject;
        Body = body;
        Status = status;
        SentAtUtc = sentAtUtc;
    }

    public Guid TenantId { get; private set; }

    public void AssignTenant(Guid tenantId)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("TenantId cannot be empty.", nameof(tenantId));
        }

        TenantId = tenantId;
    }

    public Guid BookingId { get; private set; }
    public string RecipientEmail { get; private set; } = string.Empty;
    public string NotificationType { get; private set; } = string.Empty;
    public string Subject { get; private set; } = string.Empty;
    public string Body { get; private set; } = string.Empty;
    public string Status { get; private set; } = string.Empty;
    public DateTimeOffset SentAtUtc { get; private set; }

    public static NotificationDelivery CreateSent(
        Guid bookingId,
        string recipientEmail,
        string notificationType,
        string subject,
        string body,
        DateTimeOffset sentAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(recipientEmail);
        ArgumentException.ThrowIfNullOrWhiteSpace(notificationType);
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);
        ArgumentException.ThrowIfNullOrWhiteSpace(body);

        return new NotificationDelivery(
            Guid.CreateVersion7(),
            bookingId,
            recipientEmail.Trim(),
            notificationType.Trim(),
            subject.Trim(),
            body,
            "Sent",
            sentAtUtc);
    }
}
