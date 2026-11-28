using BookingHub.Domain.Entities;
using BookingHub.Domain.Services;
using Shouldly;

namespace BookingHub.UnitTests.Domain;

public sealed class BookingPolicyTests
{
    private static readonly DateOnly CheckIn = new(2027, 1, 10);
    private static readonly DateOnly CheckOut = new(2027, 1, 13);

    [Fact]
    public void CalculateNights_ReturnsOne_ForASingleNightStay()
    {
        int nights = BookingPolicy.CalculateNights(CheckIn, CheckIn.AddDays(1));

        nights.ShouldBe(1);
    }

    [Fact]
    public void CalculateNights_ReturnsTheNumberOfNights()
    {
        int nights = BookingPolicy.CalculateNights(CheckIn, CheckOut);

        nights.ShouldBe(3);
    }

    [Fact]
    public void CalculateNights_Throws_WhenCheckOutEqualsCheckIn()
    {
        Should.Throw<ArgumentOutOfRangeException>(() =>
            BookingPolicy.CalculateNights(CheckIn, CheckIn));
    }

    [Fact]
    public void CalculateNights_Throws_WhenCheckOutIsBeforeCheckIn()
    {
        Should.Throw<ArgumentOutOfRangeException>(() =>
            BookingPolicy.CalculateNights(CheckIn, CheckIn.AddDays(-1)));
    }

    [Fact]
    public void CalculateTotalPrice_MultipliesNightsByPricePerNight()
    {
        decimal total = BookingPolicy.CalculateTotalPrice(CheckIn, CheckOut, 220.50m);

        total.ShouldBe(661.50m);
    }

    [Fact]
    public void CalculateTotalPrice_Throws_WhenPriceIsZero()
    {
        Should.Throw<ArgumentOutOfRangeException>(() =>
            BookingPolicy.CalculateTotalPrice(CheckIn, CheckOut, 0m));
    }

    [Fact]
    public void CalculateTotalPrice_Throws_WhenPriceIsNegative()
    {
        Should.Throw<ArgumentOutOfRangeException>(() =>
            BookingPolicy.CalculateTotalPrice(CheckIn, CheckOut, -10m));
    }

    [Fact]
    public void IsWithinMaxNights_ReturnsTrue_WhenNightsEqualTheLimit()
    {
        BookingPolicy.IsWithinMaxNights(CheckIn, CheckOut, 3).ShouldBeTrue();
    }

    [Fact]
    public void IsWithinMaxNights_ReturnsFalse_WhenNightsExceedTheLimit()
    {
        BookingPolicy.IsWithinMaxNights(CheckIn, CheckOut, 2).ShouldBeFalse();
    }

    [Fact]
    public void IsWithinMaxNights_Throws_WhenLimitIsNotPositive()
    {
        Should.Throw<ArgumentOutOfRangeException>(() =>
            BookingPolicy.IsWithinMaxNights(CheckIn, CheckOut, 0));
    }

    [Fact]
    public void GetCancellationFailure_ReturnsNone_BeforeTheDeadline()
    {
        DateTimeOffset now = new(2027, 1, 5, 12, 0, 0, TimeSpan.Zero);

        CancellationFailure failure = BookingPolicy.GetCancellationFailure(
            BookingStatus.Confirmed,
            CheckIn,
            now,
            cancellationHours: 0);

        failure.ShouldBe(CancellationFailure.None);
    }

    [Fact]
    public void GetCancellationFailure_ReturnsNone_ForPendingBookingBeforeDeadline()
    {
        DateTimeOffset now = new(2027, 1, 5, 12, 0, 0, TimeSpan.Zero);

        CancellationFailure failure = BookingPolicy.GetCancellationFailure(
            BookingStatus.Pending,
            CheckIn,
            now,
            cancellationHours: 0);

        failure.ShouldBe(CancellationFailure.None);
    }

    [Fact]
    public void GetCancellationFailure_AllowsCancellationOnTheCheckInDay_WhenHoursAreZero()
    {
        DateTimeOffset now = new(2027, 1, 10, 18, 0, 0, TimeSpan.Zero);

        CancellationFailure failure = BookingPolicy.GetCancellationFailure(
            BookingStatus.Confirmed,
            CheckIn,
            now,
            cancellationHours: 0);

        failure.ShouldBe(CancellationFailure.None);
    }

    [Fact]
    public void GetCancellationFailure_ClosesAfterTheCheckInDay_WhenHoursAreZero()
    {
        DateTimeOffset now = new(2027, 1, 11, 0, 0, 1, TimeSpan.Zero);

        CancellationFailure failure = BookingPolicy.GetCancellationFailure(
            BookingStatus.Confirmed,
            CheckIn,
            now,
            cancellationHours: 0);

        failure.ShouldBe(CancellationFailure.CancellationWindowClosed);
    }

    [Fact]
    public void GetCancellationFailure_ClosesAtTheStartOfTheCheckInDay_WhenHoursAreTwentyFour()
    {
        DateTimeOffset now = new(2027, 1, 10, 0, 0, 0, TimeSpan.Zero);

        CancellationFailure failure = BookingPolicy.GetCancellationFailure(
            BookingStatus.Confirmed,
            CheckIn,
            now,
            cancellationHours: 24);

        failure.ShouldBe(CancellationFailure.CancellationWindowClosed);
    }

    [Fact]
    public void GetCancellationFailure_ReturnsAlreadyCancelled_ForCancelledBookings()
    {
        CancellationFailure failure = BookingPolicy.GetCancellationFailure(
            BookingStatus.Cancelled,
            CheckIn,
            new DateTimeOffset(2027, 1, 5, 12, 0, 0, TimeSpan.Zero),
            cancellationHours: 0);

        failure.ShouldBe(CancellationFailure.AlreadyCancelled);
    }

    [Fact]
    public void GetCancellationFailure_ReturnsAlreadyCompleted_ForCompletedBookings()
    {
        CancellationFailure failure = BookingPolicy.GetCancellationFailure(
            BookingStatus.Completed,
            CheckIn,
            new DateTimeOffset(2027, 1, 5, 12, 0, 0, TimeSpan.Zero),
            cancellationHours: 0);

        failure.ShouldBe(CancellationFailure.AlreadyCompleted);
    }

    [Fact]
    public void GetCancellationFailure_Throws_WhenCancellationHoursAreNegative()
    {
        Should.Throw<ArgumentOutOfRangeException>(() =>
            BookingPolicy.GetCancellationFailure(
                BookingStatus.Confirmed,
                CheckIn,
                new DateTimeOffset(2027, 1, 5, 12, 0, 0, TimeSpan.Zero),
                cancellationHours: -1));
    }

    [Fact]
    public void GetCancellationDeadline_ReturnsStartOfCheckInDay_WhenHoursAreTwentyFour()
    {
        DateTimeOffset deadline = BookingPolicy.GetCancellationDeadline(CheckIn, cancellationHours: 24);

        deadline.ShouldBe(new DateTimeOffset(2027, 1, 10, 0, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void GetCancellationDeadline_ReturnsDayBeforeCheckIn_WhenHoursAreFortyEight()
    {
        DateTimeOffset deadline = BookingPolicy.GetCancellationDeadline(CheckIn, cancellationHours: 48);

        deadline.ShouldBe(new DateTimeOffset(2027, 1, 9, 0, 0, 0, TimeSpan.Zero));
    }
}
