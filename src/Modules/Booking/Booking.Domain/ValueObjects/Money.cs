using BookingHub.BuildingBlocks.Domain.Primitives;

namespace BookingHub.Modules.Booking.Domain.ValueObjects;

public sealed record Money
{
    public const string DefaultCurrency = "USD";

    private Money()
    {
    }

    private Money(decimal amount, string currency)
    {
        Amount = amount;
        Currency = currency;
    }

    public decimal Amount { get; private init; }

    public string Currency { get; private init; } = DefaultCurrency;

    public static Result<Money> Create(decimal amount, string currency = DefaultCurrency)
    {
        if (amount < 0m)
        {
            return Result<Money>.Failure(Error.Validation(
                "Money.NegativeAmount",
                nameof(Amount),
                "Amount cannot be negative."));
        }

        string normalizedCurrency = currency?.Trim() ?? string.Empty;
        if (!IsValidCurrencyCode(normalizedCurrency))
        {
            return Result<Money>.Failure(Error.Validation(
                "Money.InvalidCurrency",
                nameof(Currency),
                "Currency must be a 3-letter ASCII ISO code (e.g. USD)."));
        }

        decimal rounded = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
        return Result<Money>.Success(new Money(rounded, normalizedCurrency.ToUpperInvariant()));
    }

    public static Money Of(decimal amount, string currency = DefaultCurrency)
    {
        if (amount < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Amount cannot be negative.");
        }

        string normalizedCurrency = currency?.Trim() ?? string.Empty;
        if (!IsValidCurrencyCode(normalizedCurrency))
        {
            throw new ArgumentException(
                "Currency must be a 3-letter ASCII ISO code (e.g. USD).",
                nameof(currency));
        }

        decimal rounded = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
        return new Money(rounded, normalizedCurrency.ToUpperInvariant());
    }

    public static Money Zero(string currency = DefaultCurrency) => Of(0m, currency);

    public Result<Money> TryAdd(Money other)
    {
        ArgumentNullException.ThrowIfNull(other);

        if (!string.Equals(Currency, other.Currency, StringComparison.Ordinal))
        {
            return Result<Money>.Failure(Error.Validation(
                "Money.CurrencyMismatch",
                nameof(Currency),
                $"Cannot add money in different currencies ('{Currency}' and '{other.Currency}')."));
        }

        decimal sum = decimal.Round(Amount + other.Amount, 2, MidpointRounding.AwayFromZero);
        return Result<Money>.Success(new Money(sum, Currency));
    }

    public Money Add(Money other)
    {
        ArgumentNullException.ThrowIfNull(other);

        if (!string.Equals(Currency, other.Currency, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Cannot add money in different currencies ('{Currency}' and '{other.Currency}').");
        }

        decimal sum = decimal.Round(Amount + other.Amount, 2, MidpointRounding.AwayFromZero);
        return new Money(sum, Currency);
    }

    public static Money operator +(Money left, Money right)
    {
        ArgumentNullException.ThrowIfNull(left);
        return left.Add(right);
    }

    public Money Multiply(decimal factor)
    {
        if (factor < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(factor), "Multiplication factor cannot be negative.");
        }

        decimal product = decimal.Round(Amount * factor, 2, MidpointRounding.AwayFromZero);
        return new Money(product, Currency);
    }

    public override string ToString() => FormattableString.Invariant($"{Amount:0.00} {Currency}");

    private static bool IsValidCurrencyCode(string currency) =>
        currency.Length == 3
        && char.IsAsciiLetter(currency[0])
        && char.IsAsciiLetter(currency[1])
        && char.IsAsciiLetter(currency[2]);
}
