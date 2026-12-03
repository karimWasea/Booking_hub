using BookingHub.BuildingBlocks.Domain.Primitives;

namespace BookingHub.Modules.Booking.Domain.ValueObjects;

public sealed record Email
{
    public const int MaxLength = 254;

    private Email()
    {
    }

    private Email(string value)
    {
        Value = value;
    }

    public string Value { get; private init; } = string.Empty;

    public static Result<Email> Create(string value)
    {
        string normalized = value?.Trim() ?? string.Empty;
        if (normalized.Length == 0)
        {
            return Result<Email>.Failure(Error.Validation(
                "Email.Empty",
                nameof(Email),
                "Email address is required."));
        }

        if (normalized.Length > MaxLength)
        {
            return Result<Email>.Failure(Error.Validation(
                "Email.TooLong",
                nameof(Email),
                $"Email address cannot exceed {MaxLength} characters."));
        }

        if (!IsValidEmailFormat(normalized))
        {
            return Result<Email>.Failure(Error.Validation(
                "Email.InvalidFormat",
                nameof(Email),
                "Email address format is invalid."));
        }

        return Result<Email>.Success(new Email(normalized));
    }

    public static Email Of(string value)
    {
        Result<Email> result = Create(value);
        if (result.IsFailure)
        {
            throw new ArgumentException(result.Error!.Message, nameof(value));
        }

        return result.Value!;
    }

    public override string ToString() => Value;

    private static bool IsValidEmailFormat(string email)
    {
        foreach (char c in email)
        {
            if (char.IsWhiteSpace(c))
            {
                return false;
            }
        }

        int atIndex = email.IndexOf('@');
        if (atIndex <= 0 || atIndex != email.LastIndexOf('@') || atIndex == email.Length - 1)
        {
            return false;
        }

        ReadOnlySpan<char> domain = email.AsSpan(atIndex + 1);
        int dotIndex = domain.IndexOf('.');
        if (dotIndex <= 0 || dotIndex == domain.Length - 1)
        {
            return false;
        }

        if (domain[^1] == '.' || domain.Contains("..", StringComparison.Ordinal))
        {
            return false;
        }

        return true;
    }
}
