using BookingHub.Application.Dtos;
using BookingHub.Application.Validators;
using FluentValidation.Results;
using Shouldly;

namespace BookingHub.UnitTests.Application;

public sealed class ValidatorTests
{
    private static readonly TimeProvider FixedTime =
        new FixedTimeProvider(new DateTimeOffset(2027, 1, 10, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void SearchHotelsRequestValidator_Fails_WhenOnlyOneDateIsProvided()
    {
        var validator = new SearchHotelsRequestValidator(FixedTime);

        ValidationResult result = validator.Validate(new SearchHotelsRequest
        {
            CheckIn = new DateOnly(2027, 1, 12)
        });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(SearchHotelsRequest.CheckIn));
    }

    [Fact]
    public void SearchHotelsRequestValidator_Fails_WhenCheckInIsInThePast()
    {
        var validator = new SearchHotelsRequestValidator(FixedTime);

        ValidationResult result = validator.Validate(new SearchHotelsRequest
        {
            CheckIn = new DateOnly(2027, 1, 9),
            CheckOut = new DateOnly(2027, 1, 12)
        });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(SearchHotelsRequest.CheckIn));
    }

    [Fact]
    public void CreateBookingRequestValidator_Fails_ForPastCheckInAndInvalidEmail()
    {
        var validator = new CreateBookingRequestValidator(FixedTime);

        ValidationResult result = validator.Validate(new CreateBookingRequest
        {
            RoomTypeId = Guid.NewGuid(),
            GuestName = "Karim Naser",
            GuestEmail = "not-an-email",
            CheckIn = new DateOnly(2027, 1, 9),
            CheckOut = new DateOnly(2027, 1, 9),
            Guests = 0
        });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateBookingRequest.GuestEmail));
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateBookingRequest.CheckIn));
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateBookingRequest.CheckOut));
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateBookingRequest.Guests));
    }

    [Fact]
    public void CreateHotelRequestValidator_Fails_WhenStarsOutOfRange()
    {
        var validator = new CreateHotelRequestValidator();

        ValidationResult result = validator.Validate(new CreateHotelRequest
        {
            Name = "Hotel",
            City = "Cairo",
            Address = "1 Main St",
            Stars = 6
        });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateHotelRequest.Stars));
    }

    [Fact]
    public void CreateRoomTypeRequestValidator_AcceptsMinimumPriceOfOneCent()
    {
        var validator = new CreateRoomTypeRequestValidator();

        ValidationResult result = validator.Validate(new CreateRoomTypeRequest
        {
            Name = "Budget Bed",
            Capacity = 1,
            PricePerNight = 0.01m,
            Count = 1
        });

        result.IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(1000000.01)]
    public void ChangeRoomTypePriceRequestValidator_Fails_WhenPriceOutOfRange(decimal price)
    {
        var validator = new ChangeRoomTypePriceRequestValidator();

        ValidationResult result = validator.Validate(new ChangeRoomTypePriceRequest
        {
            PricePerNight = price
        });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(ChangeRoomTypePriceRequest.PricePerNight));
    }

    [Theory]
    [InlineData(0.01)]
    [InlineData(250.00)]
    [InlineData(1000000.00)]
    public void ChangeRoomTypePriceRequestValidator_Succeeds_WhenPriceWithinRange(decimal price)
    {
        var validator = new ChangeRoomTypePriceRequestValidator();

        ValidationResult result = validator.Validate(new ChangeRoomTypePriceRequest
        {
            PricePerNight = price
        });

        result.IsValid.ShouldBeTrue();
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
