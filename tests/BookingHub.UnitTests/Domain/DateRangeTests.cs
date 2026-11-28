using BookingHub.Domain.Primitives;
using BookingHub.Domain.ValueObjects;
using Shouldly;

namespace BookingHub.UnitTests.Domain;

public sealed class DateRangeTests
{
    [Fact]
    public void Create_Succeeds_WhenCheckOutIsAfterCheckIn()
    {
        DateOnly checkIn = new(2027, 6, 10);
        DateOnly checkOut = new(2027, 6, 13);

        Result<DateRange> result = DateRange.Create(checkIn, checkOut);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.CheckIn.ShouldBe(checkIn);
        result.Value.CheckOut.ShouldBe(checkOut);
        result.Value.Nights.ShouldBe(3);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_Fails_WhenCheckOutIsNotAfterCheckIn(int offsetDays)
    {
        DateOnly checkIn = new(2027, 6, 10);
        DateOnly checkOut = checkIn.AddDays(offsetDays);

        Result<DateRange> result = DateRange.Create(checkIn, checkOut);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Type.ShouldBe(ErrorType.Validation);
        result.Error.Message.ShouldBe("Check-out date must be after check-in date.");
        result.Error.ValidationErrors.ShouldNotBeNull();
        result.Error.ValidationErrors.ShouldContainKey("CheckOut");
    }

    [Fact]
    public void Of_Throws_WhenCheckOutIsNotAfterCheckIn()
    {
        DateOnly day = new(2027, 6, 10);

        Should.Throw<ArgumentOutOfRangeException>(() => DateRange.Of(day, day));
        Should.Throw<ArgumentOutOfRangeException>(() => DateRange.Of(day, day.AddDays(-1)));
    }

    [Fact]
    public void Overlaps_TreatsIntervalAsHalfOpen()
    {
        DateRange stay = DateRange.Of(new DateOnly(2027, 6, 10), new DateOnly(2027, 6, 13));
        DateRange adjacentBefore = DateRange.Of(new DateOnly(2027, 6, 8), new DateOnly(2027, 6, 10));
        DateRange adjacentAfter = DateRange.Of(new DateOnly(2027, 6, 13), new DateOnly(2027, 6, 15));
        DateRange partialOverlap = DateRange.Of(new DateOnly(2027, 6, 12), new DateOnly(2027, 6, 16));
        DateRange contained = DateRange.Of(new DateOnly(2027, 6, 11), new DateOnly(2027, 6, 12));

        stay.Overlaps(adjacentBefore).ShouldBeFalse();
        stay.Overlaps(adjacentAfter).ShouldBeFalse();
        stay.Overlaps(partialOverlap).ShouldBeTrue();
        stay.Overlaps(contained).ShouldBeTrue();
        contained.Overlaps(stay).ShouldBeTrue();
    }

    [Fact]
    public void EnumerateNights_ReturnsEachNightFromCheckInToCheckOutMinusOne()
    {
        DateRange stay = DateRange.Of(new DateOnly(2027, 1, 30), new DateOnly(2027, 2, 2));

        DateOnly[] nights = stay.EnumerateNights().ToArray();

        nights.ShouldBe(
        [
            new DateOnly(2027, 1, 30),
            new DateOnly(2027, 1, 31),
            new DateOnly(2027, 2, 1)
        ]);
    }
}
