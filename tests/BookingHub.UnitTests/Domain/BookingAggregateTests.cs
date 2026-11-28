using BookingHub.Domain.Entities;
using BookingHub.Domain.Events;
using BookingHub.Domain.Identifiers;
using BookingHub.Domain.Policies;
using BookingHub.Domain.Primitives;
using BookingHub.Domain.ValueObjects;
using Shouldly;

namespace BookingHub.UnitTests.Domain;

public sealed class BookingAggregateTests
{
    private static readonly DateTimeOffset CreatedAt = new(2027, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly Email GuestEmail = Email.Of("alice@example.com");
    private static readonly WeekendPricingPolicy PricingPolicy = new();
    private static readonly StandardCancellationPolicy CancellationPolicy = new();

    private static Booking CreateValidPendingBooking(
        DateRange? stay = null,
        Money? pricePerNight = null)
    {
        // Thu Jan 14 -> Sun Jan 17 (Thu=100, Fri=120, Sat=120 => 340)
        DateRange effectiveStay = stay ?? DateRange.Of(new DateOnly(2027, 1, 14), new DateOnly(2027, 1, 17));
        Money effectivePrice = pricePerNight ?? Money.Of(100m, "USD");

        Result<Booking> result = Booking.Create(
            RoomTypeId.New(),
            "  Alice Smith  ",
            GuestEmail,
            effectiveStay,
            guests: 2,
            roomCapacity: 2,
            pricePerNight: effectivePrice,
            pricingPolicy: PricingPolicy,
            maxNights: 30,
            nowUtc: CreatedAt);

        result.IsSuccess.ShouldBeTrue();
        return result.Value!;
    }

    [Fact]
    public void Create_ComputesTotalPriceUsingPolicy_StartsPending_AndRaisesEvent()
    {
        Booking booking = CreateValidPendingBooking();

        booking.Id.ShouldNotBe(BookingId.Empty);
        booking.GuestName.ShouldBe("Alice Smith");
        booking.GuestEmail.ShouldBe(GuestEmail);
        booking.Status.ShouldBe(BookingStatus.Pending);
        booking.PricePerNight.ShouldBe(Money.Of(100m, "USD"));
        booking.TotalPrice.ShouldBe(Money.Of(340m, "USD"));
        booking.CreatedAtUtc.ShouldBe(CreatedAt);
        booking.ConfirmedAtUtc.ShouldBeNull();
        booking.CancelledAtUtc.ShouldBeNull();
        booking.CompletedAtUtc.ShouldBeNull();
        booking.CancellationFee.ShouldBeNull();

        BookingCreatedDomainEvent ev = booking.DomainEvents.ShouldHaveSingleItem()
            .ShouldBeOfType<BookingCreatedDomainEvent>();
        ev.BookingId.ShouldBe(booking.Id);
        ev.RoomTypeId.ShouldBe(booking.RoomTypeId);
        ev.Stay.ShouldBe(booking.Stay);
        ev.TotalPrice.ShouldBe(Money.Of(340m, "USD"));
        ev.OccurredAtUtc.ShouldBe(CreatedAt);
    }

    [Fact]
    public void Create_RejectsCapacityExceeded_MaxNightsExceeded_BlankGuest_AndZeroPrice()
    {
        DateRange stay = DateRange.Of(new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 15));

        Result<Booking> overCapacity = Booking.Create(
            RoomTypeId.New(),
            "Alice",
            GuestEmail,
            stay,
            guests: 3,
            roomCapacity: 2,
            pricePerNight: Money.Of(100m),
            pricingPolicy: PricingPolicy,
            maxNights: 30,
            nowUtc: CreatedAt);
        overCapacity.IsFailure.ShouldBeTrue();
        overCapacity.Error!.ValidationErrors!.ShouldContainKey("Guests");

        Result<Booking> tooManyNights = Booking.Create(
            RoomTypeId.New(),
            "Alice",
            GuestEmail,
            stay,
            guests: 2,
            roomCapacity: 2,
            pricePerNight: Money.Of(100m),
            pricingPolicy: PricingPolicy,
            maxNights: 3,
            nowUtc: CreatedAt);
        tooManyNights.IsFailure.ShouldBeTrue();
        tooManyNights.Error!.Message.ShouldBe("Bookings cannot exceed 3 night(s).");
        tooManyNights.Error.ValidationErrors!.ShouldContainKey("CheckOut");

        Result<Booking> blankGuest = Booking.Create(
            RoomTypeId.New(),
            "   ",
            GuestEmail,
            stay,
            guests: 1,
            roomCapacity: 2,
            pricePerNight: Money.Of(100m),
            pricingPolicy: PricingPolicy,
            maxNights: 30,
            nowUtc: CreatedAt);
        blankGuest.IsFailure.ShouldBeTrue();

        Result<Booking> zeroPrice = Booking.Create(
            RoomTypeId.New(),
            "Alice",
            GuestEmail,
            stay,
            guests: 1,
            roomCapacity: 2,
            pricePerNight: Money.Zero(),
            pricingPolicy: PricingPolicy,
            maxNights: 30,
            nowUtc: CreatedAt);
        zeroPrice.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void Lifecycle_PendingToConfirmedToCompleted_RaisesEvents()
    {
        Booking booking = CreateValidPendingBooking();
        booking.ClearDomainEvents();

        DateTimeOffset confirmTime = CreatedAt.AddMinutes(5);
        Result confirmResult = booking.Confirm(confirmTime);
        confirmResult.IsSuccess.ShouldBeTrue();
        booking.Status.ShouldBe(BookingStatus.Confirmed);
        booking.ConfirmedAtUtc.ShouldBe(confirmTime);
        booking.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<BookingConfirmedDomainEvent>();

        booking.ClearDomainEvents();

        DateTimeOffset completeTime = new(2027, 1, 17, 11, 0, 0, TimeSpan.Zero);
        Result completeResult = booking.Complete(completeTime);
        completeResult.IsSuccess.ShouldBeTrue();
        booking.Status.ShouldBe(BookingStatus.Completed);
        booking.CompletedAtUtc.ShouldBe(completeTime);
        booking.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<BookingCompletedDomainEvent>();
    }

    [Fact]
    public void Cancel_AppliesFreeAndLateFees_AndRaisesBookingCancelledDomainEvent()
    {
        Booking earlyBooking = CreateValidPendingBooking();
        earlyBooking.Confirm(CreatedAt.AddMinutes(1));
        earlyBooking.ClearDomainEvents();

        // CheckIn is Jan 14; Jan 10 is > 48h before => free cancellation
        DateTimeOffset earlyCancelTime = new(2027, 1, 10, 12, 0, 0, TimeSpan.Zero);
        Result earlyResult = earlyBooking.Cancel(earlyCancelTime, CancellationPolicy);

        earlyResult.IsSuccess.ShouldBeTrue();
        earlyBooking.Status.ShouldBe(BookingStatus.Cancelled);
        earlyBooking.CancelledAtUtc.ShouldBe(earlyCancelTime);
        earlyBooking.CancellationFee.ShouldBe(Money.Zero("USD"));
        BookingCancelledDomainEvent earlyEvent = earlyBooking.DomainEvents.ShouldHaveSingleItem()
            .ShouldBeOfType<BookingCancelledDomainEvent>();
        earlyEvent.CancellationFee.ShouldBe(Money.Zero("USD"));

        // Late cancellation within 48h => 1-night fee
        Booking lateBooking = CreateValidPendingBooking();
        lateBooking.ClearDomainEvents();

        DateTimeOffset lateCancelTime = new(2027, 1, 13, 12, 0, 0, TimeSpan.Zero);
        Result lateResult = lateBooking.Cancel(lateCancelTime, CancellationPolicy);

        lateResult.IsSuccess.ShouldBeTrue();
        lateBooking.Status.ShouldBe(BookingStatus.Cancelled);
        lateBooking.CancellationFee.ShouldBe(Money.Of(100m, "USD"));
        BookingCancelledDomainEvent lateEvent = lateBooking.DomainEvents.ShouldHaveSingleItem()
            .ShouldBeOfType<BookingCancelledDomainEvent>();
        lateEvent.CancellationFee.ShouldBe(Money.Of(100m, "USD"));
    }

    [Fact]
    public void Cancel_Fails_WhenPolicyDeniesCancellation()
    {
        Booking booking = CreateValidPendingBooking();
        booking.Confirm(CreatedAt.AddMinutes(1));
        booking.ClearDomainEvents();

        // CheckIn is Jan 14; Jan 15 is after check-in day
        DateTimeOffset afterCheckIn = new(2027, 1, 15, 0, 0, 0, TimeSpan.Zero);
        Result result = booking.Cancel(afterCheckIn, CancellationPolicy);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Type.ShouldBe(ErrorType.Conflict);
        result.Error.Title.ShouldBe("Cannot cancel booking after check-in");
        booking.Status.ShouldBe(BookingStatus.Confirmed);
        booking.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public void InvalidStateTransitions_ReturnConflictAndLeaveStateUnchanged()
    {
        // Pending cannot Complete directly
        Booking pending = CreateValidPendingBooking();
        Result completeFromPending = pending.Complete(CreatedAt.AddDays(5));
        completeFromPending.IsFailure.ShouldBeTrue();
        completeFromPending.Error!.Code.ShouldBe("Booking.InvalidTransition");
        pending.Status.ShouldBe(BookingStatus.Pending);

        // Confirmed cannot Confirm again
        pending.Confirm(CreatedAt.AddMinutes(1)).IsSuccess.ShouldBeTrue();
        Result confirmTwice = pending.Confirm(CreatedAt.AddMinutes(2));
        confirmTwice.IsFailure.ShouldBeTrue();
        confirmTwice.Error!.Code.ShouldBe("Booking.InvalidTransition");

        // Completed cannot be Cancelled, Confirmed, or Completed again
        pending.Complete(CreatedAt.AddDays(10)).IsSuccess.ShouldBeTrue();
        Result cancelCompleted = pending.Cancel(CreatedAt.AddDays(1), CancellationPolicy);
        cancelCompleted.IsFailure.ShouldBeTrue();
        cancelCompleted.Error!.Code.ShouldBe("Booking.AlreadyCompleted");

        pending.Confirm(CreatedAt.AddDays(11)).IsFailure.ShouldBeTrue();
        pending.Complete(CreatedAt.AddDays(11)).IsFailure.ShouldBeTrue();

        // Cancelled cannot be Cancelled again, Confirmed, or Completed
        Booking cancelled = CreateValidPendingBooking();
        cancelled.Cancel(new DateTimeOffset(2027, 1, 5, 0, 0, 0, TimeSpan.Zero), CancellationPolicy)
            .IsSuccess.ShouldBeTrue();

        Result cancelTwice = cancelled.Cancel(new DateTimeOffset(2027, 1, 6, 0, 0, 0, TimeSpan.Zero), CancellationPolicy);
        cancelTwice.IsFailure.ShouldBeTrue();
        cancelTwice.Error!.Code.ShouldBe("Booking.AlreadyCancelled");

        cancelled.Confirm(CreatedAt.AddDays(2)).IsFailure.ShouldBeTrue();
        cancelled.Complete(CreatedAt.AddDays(2)).IsFailure.ShouldBeTrue();
    }
}
