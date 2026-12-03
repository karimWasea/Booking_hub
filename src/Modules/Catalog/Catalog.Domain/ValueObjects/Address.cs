using BookingHub.BuildingBlocks.Domain.Primitives;

namespace BookingHub.Modules.Catalog.Domain.ValueObjects;

public sealed record Address
{
    public const int MaxCityLength = 100;
    public const int MaxStreetLength = 300;

    private Address()
    {
    }

    private Address(string city, string street)
    {
        City = city;
        Street = street;
    }

    public string City { get; private init; } = string.Empty;

    public string Street { get; private init; } = string.Empty;

    public static Result<Address> Create(string city, string street)
    {
        string normalizedCity = city?.Trim() ?? string.Empty;
        if (normalizedCity.Length == 0)
        {
            return Result<Address>.Failure(Error.Validation(
                "Address.EmptyCity",
                nameof(City),
                "City is required."));
        }

        if (normalizedCity.Length > MaxCityLength)
        {
            return Result<Address>.Failure(Error.Validation(
                "Address.CityTooLong",
                nameof(City),
                $"City cannot exceed {MaxCityLength} characters."));
        }

        string normalizedStreet = street?.Trim() ?? string.Empty;
        if (normalizedStreet.Length == 0)
        {
            return Result<Address>.Failure(Error.Validation(
                "Address.EmptyStreet",
                nameof(Street),
                "Street address is required."));
        }

        if (normalizedStreet.Length > MaxStreetLength)
        {
            return Result<Address>.Failure(Error.Validation(
                "Address.StreetTooLong",
                nameof(Street),
                $"Street address cannot exceed {MaxStreetLength} characters."));
        }

        return Result<Address>.Success(new Address(normalizedCity, normalizedStreet));
    }

    public static Address Of(string city, string street)
    {
        Result<Address> result = Create(city, street);
        if (result.IsFailure)
        {
            throw new ArgumentException(result.Error!.Message);
        }

        return result.Value!;
    }

    public override string ToString() => $"{Street}, {City}";
}
