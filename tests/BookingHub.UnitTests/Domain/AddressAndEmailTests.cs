using BookingHub.Domain.Primitives;
using BookingHub.Domain.ValueObjects;
using Shouldly;

namespace BookingHub.UnitTests.Domain;

public sealed class AddressAndEmailTests
{
    [Fact]
    public void Address_Create_TrimsValues_AndSupportsValueEquality()
    {
        Result<Address> first = Address.Create("  Paris  ", "  10 Rue de Rivoli  ");
        Address second = Address.Of("Paris", "10 Rue de Rivoli");

        first.IsSuccess.ShouldBeTrue();
        first.Value!.City.ShouldBe("Paris");
        first.Value.Street.ShouldBe("10 Rue de Rivoli");
        first.Value.ShouldBe(second);
    }

    [Fact]
    public void Address_Create_RejectsBlankOrOverlongFields()
    {
        Address.Create("   ", "123 Main St").IsFailure.ShouldBeTrue();
        Address.Create("Paris", "   ").IsFailure.ShouldBeTrue();
        Address.Create(new string('a', 101), "123 Main St").IsFailure.ShouldBeTrue();
        Address.Create("Paris", new string('a', 301)).IsFailure.ShouldBeTrue();

        Address.Create(new string('a', 100), new string('b', 300)).IsSuccess.ShouldBeTrue();
        Should.Throw<ArgumentException>(() => Address.Of("", "123 Main St"));
    }

    [Fact]
    public void Email_Create_TrimsValidEmail()
    {
        Result<Email> result = Email.Create("  guest.user@example.com  ");

        result.IsSuccess.ShouldBeTrue();
        result.Value!.Value.ShouldBe("guest.user@example.com");
        result.Value.ShouldBe(Email.Of("guest.user@example.com"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-an-email")]
    [InlineData("@example.com")]
    [InlineData("guest@")]
    [InlineData("guest@localhost")]
    [InlineData("guest@.example.com")]
    [InlineData("guest@example.com.")]
    [InlineData("guest@example..com")]
    [InlineData("a@b@example.com")]
    [InlineData("guest name@example.com")]
    public void Email_Create_RejectsInvalidFormats(string value)
    {
        Result<Email> result = Email.Create(value);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Type.ShouldBe(ErrorType.Validation);
    }

    [Fact]
    public void Email_Create_RejectsEmailsLongerThan254Characters()
    {
        string tooLong = $"{new string('a', 245)}@example.com"; // 257 chars
        string atLimit = $"{new string('a', 242)}@example.com"; // 254 chars

        Email.Create(tooLong).IsFailure.ShouldBeTrue();
        Email.Create(atLimit).IsSuccess.ShouldBeTrue();
        Should.Throw<ArgumentException>(() => Email.Of(tooLong));
    }
}
