using BookingHub.Domain.Primitives;
using BookingHub.Domain.ValueObjects;
using Shouldly;

namespace BookingHub.UnitTests.Domain;

public sealed class MoneyTests
{
    [Fact]
    public void Create_NormalizesCurrencyAndRoundsAwayFromZero()
    {
        Result<Money> result = Money.Create(10.005m, " eur ");

        result.IsSuccess.ShouldBeTrue();
        result.Value!.Amount.ShouldBe(10.01m);
        result.Value.Currency.ShouldBe("EUR");
    }

    [Fact]
    public void Create_DefaultsToUsd()
    {
        Result<Money> result = Money.Create(150m);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.Amount.ShouldBe(150m);
        result.Value.Currency.ShouldBe(Money.DefaultCurrency);
    }

    [Fact]
    public void Create_Fails_WhenAmountIsNegative()
    {
        Result<Money> result = Money.Create(-0.01m);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Type.ShouldBe(ErrorType.Validation);
        result.Error.Code.ShouldBe("Money.NegativeAmount");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("US")]
    [InlineData("USDD")]
    [InlineData("12A")]
    [InlineData("U$D")]
    public void Create_Fails_WhenCurrencyIsInvalid(string currency)
    {
        Result<Money> result = Money.Create(10m, currency);

        result.IsFailure.ShouldBeTrue();
        result.Error!.Type.ShouldBe(ErrorType.Validation);
        result.Error.Code.ShouldBe("Money.InvalidCurrency");
    }

    [Fact]
    public void Of_Throws_WhenInvalid()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => Money.Of(-1m));
        Should.Throw<ArgumentException>(() => Money.Of(10m, "INVALID"));
    }

    [Fact]
    public void Zero_CreatesZeroAmountInGivenCurrency()
    {
        Money zero = Money.Zero("gbp");

        zero.Amount.ShouldBe(0m);
        zero.Currency.ShouldBe("GBP");
    }

    [Fact]
    public void AddAndOperatorPlus_SumSameCurrency()
    {
        Money a = Money.Of(100.25m, "USD");
        Money b = Money.Of(49.75m, "usd");

        Money sum = a + b;

        sum.Amount.ShouldBe(150.00m);
        sum.Currency.ShouldBe("USD");
        a.Add(b).ShouldBe(sum);

        Result<Money> trySum = a.TryAdd(b);
        trySum.IsSuccess.ShouldBeTrue();
        trySum.Value.ShouldBe(sum);
    }

    [Fact]
    public void Add_Throws_AndTryAddFails_WhenCurrenciesDiffer()
    {
        Money usd = Money.Of(100m, "USD");
        Money eur = Money.Of(100m, "EUR");

        Should.Throw<InvalidOperationException>(() => usd.Add(eur));
        Should.Throw<InvalidOperationException>(() => _ = usd + eur);

        Result<Money> trySum = usd.TryAdd(eur);
        trySum.IsFailure.ShouldBeTrue();
        trySum.Error!.Type.ShouldBe(ErrorType.Validation);
        trySum.Error.Code.ShouldBe("Money.CurrencyMismatch");
    }

    [Fact]
    public void Multiply_RoundsAwayFromZero_AndRejectsNegativeFactor()
    {
        Money basePrice = Money.Of(99.99m, "USD");

        Money increased = basePrice.Multiply(1.20m);

        increased.Amount.ShouldBe(119.99m);
        increased.Currency.ShouldBe("USD");
        basePrice.Multiply(0m).ShouldBe(Money.Zero("USD"));

        Should.Throw<ArgumentOutOfRangeException>(() => basePrice.Multiply(-0.5m));
    }

    [Fact]
    public void Equality_ComparesAmountAndCurrencyByValue()
    {
        Money first = Money.Of(100m, "usd");
        Money second = Money.Of(100.00m, "USD");
        Money differentCurrency = Money.Of(100m, "EUR");

        first.ShouldBe(second);
        first.ShouldNotBe(differentCurrency);
    }
}
