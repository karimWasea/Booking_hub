using BookingHub.Domain.Policies;
using BookingHub.Domain.ValueObjects;
using Shouldly;

namespace BookingHub.UnitTests.Domain;

public sealed class StandardCancellationPolicyTests
{
    private static readonly DateOnly CheckIn = new(2027, 1, 10);
    private static readonly Money PricePerNight = Money.Of(200m, "USD");

    [Fact]
    public void Constructor_RejectsNegativeHours()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new StandardCancellationPolicy(freeCancellationHours: -1));
        Should.Throw<ArgumentOutOfRangeException>(() => new StandardCancellationPolicy(cancellationCutoffHours: -1));
    }

    [Fact]
    public void Evaluate_AllowsFreeCancellation_Before48HoursOfCheckIn()
    {
        StandardCancellationPolicy policy = new();
        DateTimeOffset now = new(2027, 1, 7, 23, 59, 59, TimeSpan.Zero);

        CancellationEvaluation eval = policy.Evaluate(CheckIn, PricePerNight, now);

        eval.IsAllowed.ShouldBeTrue();
        eval.Fee.ShouldBe(Money.Zero("USD"));
        eval.DenialCode.ShouldBeNull();
    }

    [Fact]
    public void Evaluate_ChargesOneNightFee_AtAndAfterFreeDeadlineBeforeCutoff()
    {
        StandardCancellationPolicy policy = new();
        DateTimeOffset atFreeDeadline = new(2027, 1, 8, 0, 0, 0, TimeSpan.Zero);
        DateTimeOffset onCheckInDay = new(2027, 1, 10, 18, 0, 0, TimeSpan.Zero);

        CancellationEvaluation evalAtBoundary = policy.Evaluate(CheckIn, PricePerNight, atFreeDeadline);
        CancellationEvaluation evalOnCheckIn = policy.Evaluate(CheckIn, PricePerNight, onCheckInDay);

        evalAtBoundary.IsAllowed.ShouldBeTrue();
        evalAtBoundary.Fee.ShouldBe(PricePerNight);

        evalOnCheckIn.IsAllowed.ShouldBeTrue();
        evalOnCheckIn.Fee.ShouldBe(PricePerNight);
    }

    [Fact]
    public void Evaluate_DeniesAfterCheckInDay_WhenCutoffHoursIsZero()
    {
        StandardCancellationPolicy policy = new(cancellationCutoffHours: 0);
        DateTimeOffset afterCheckInDay = new(2027, 1, 11, 0, 0, 0, TimeSpan.Zero);

        CancellationEvaluation eval = policy.Evaluate(CheckIn, PricePerNight, afterCheckInDay);

        eval.IsAllowed.ShouldBeFalse();
        eval.Fee.ShouldBe(Money.Zero("USD"));
        eval.DenialTitle.ShouldBe("Cannot cancel booking after check-in");
        eval.DenialMessage.ShouldNotBeNull();
        eval.DenialMessage.ShouldContain("2027-01-10");
    }

    [Fact]
    public void Evaluate_DeniesAtDeadlineWithFormattedUtcTimestamp_WhenCutoffHoursIsPositive()
    {
        StandardCancellationPolicy policy = new(freeCancellationHours: 48, cancellationCutoffHours: 24);
        DateTimeOffset atDeadline = new(2027, 1, 10, 0, 0, 0, TimeSpan.Zero);

        CancellationEvaluation eval = policy.Evaluate(CheckIn, PricePerNight, atDeadline);

        eval.IsAllowed.ShouldBeFalse();
        eval.Fee.ShouldBe(Money.Zero("USD"));
        eval.DenialTitle.ShouldBe("Cancellation window closed");
        eval.DenialMessage.ShouldNotBeNull();
        eval.DenialMessage.ShouldContain("2027-01-10 00:00");
    }

    [Fact]
    public void Deadlines_AreComputedInUtc()
    {
        StandardCancellationPolicy policy = new(freeCancellationHours: 48, cancellationCutoffHours: 24);

        policy.GetFreeCancellationDeadline(CheckIn)
            .ShouldBe(new DateTimeOffset(2027, 1, 8, 0, 0, 0, TimeSpan.Zero));
        policy.GetCancellationDeadline(CheckIn)
            .ShouldBe(new DateTimeOffset(2027, 1, 10, 0, 0, 0, TimeSpan.Zero));
    }
}
