using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.BuildingBlocks.Infrastructure.Persistence;
using BookingHub.Modules.Catalog.Domain.Entities;
using BookingHub.Modules.Catalog.Domain.Identifiers;
using BookingHub.Modules.Catalog.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace BookingHub.Modules.Catalog.Infrastructure.Data;

public sealed class CatalogDataSeeder(
    CatalogDbContext dbContext,
    IConfiguration configuration) : IModuleDataSeeder
{
    private const int BatchSize = 500;

    private static readonly string[] Cities =
    [
        "Cairo", "Alexandria", "Sharm El Sheikh", "Hurghada", "Luxor",
        "Aswan", "Dahab", "El Gouna", "Marsa Alam", "North Coast"
    ];

    private static readonly string[] Prefixes =
    [
        "Grand", "Royal", "Nile", "Oasis", "Coral", "Sunset", "Pearl", "Golden",
        "Emerald", "Azure", "Palm", "Mirage", "Horizon", "Serenity", "Imperial", "Breeze"
    ];

    private static readonly string[] Suffixes =
    [
        "Palace", "Resort", "Suites", "Hotel", "Inn", "Retreat", "Lodge", "Boutique", "Plaza", "Villas"
    ];

    private static readonly string[] Districts =
    [
        "Corniche", "Bay Promenade", "Marina District", "Central Boulevard",
        "Garden Quarter", "Beachfront Road", "Heritage Square", "Lagoon Avenue"
    ];

    public int Order => 10;

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        int targetCount = Math.Max(10, configuration.GetValue<int?>("Database:SeedHotelCount") ?? 10);
        int existingCount = await dbContext.Hotels.CountAsync(cancellationToken);

        if (existingCount >= targetCount)
        {
            return;
        }

        bool previousAutoDetect = dbContext.ChangeTracker.AutoDetectChangesEnabled;
        dbContext.ChangeTracker.AutoDetectChangesEnabled = false;

        try
        {
            if (existingCount == 0)
            {
                List<Hotel> curatedHotels = BuildCuratedHotels();
                dbContext.Hotels.AddRange(curatedHotels);
                await dbContext.SaveChangesAsync(cancellationToken);
                dbContext.ChangeTracker.Clear();
                existingCount = curatedHotels.Count;
            }

            if (targetCount > existingCount)
            {
                int startIndex = Math.Max(11, existingCount + 1);
                List<Hotel> batch = new(BatchSize);

                for (int i = startIndex; i <= targetCount; i++)
                {
                    batch.Add(BuildGeneratedHotel(i));

                    if (batch.Count >= BatchSize || i == targetCount)
                    {
                        dbContext.Hotels.AddRange(batch);
                        await dbContext.SaveChangesAsync(cancellationToken);
                        dbContext.ChangeTracker.Clear();
                        batch.Clear();
                    }
                }
            }
        }
        finally
        {
            dbContext.ChangeTracker.AutoDetectChangesEnabled = previousAutoDetect;
        }
    }

    private static Hotel BuildGeneratedHotel(int index)
    {
        string city = Cities[(index - 1) % Cities.Length];
        string prefix = Prefixes[(index * 7) % Prefixes.Length];
        string suffix = Suffixes[(index * 13) % Suffixes.Length];
        string district = Districts[(index * 5) % Districts.Length];
        int stars = 3 + (index % 3); // 3, 4, or 5 stars
        decimal basePrice = stars switch
        {
            5 => 160m + (index % 12) * 15m,
            4 => 95m + (index % 10) * 10m,
            _ => 55m + (index % 8) * 7m
        };

        string hotelId = $"01950000-0000-7000-8000-{index:D12}";
        string name = $"{prefix} {city} {suffix} #{index}";
        string address = $"{(index % 450) + 1} {district}, {city}";
        string description =
            $"{stars}-star hospitality property in {city} offering modern rooms and seamless BookingHub reservations.";

        List<(string Id, string Name, int Capacity, decimal PricePerNight, int Count)> roomTypes =
        [
            ($"01950000-0000-7000-8100-{index:D10}01", "Standard Double", 2, basePrice, 10 + (index % 15)),
            ($"01950000-0000-7000-8100-{index:D10}02", "Deluxe Suite", 4, decimal.Round(basePrice * 1.75m, 2), 4 + (index % 8))
        ];

        if (index % 3 == 0)
        {
            roomTypes.Add((
                $"01950000-0000-7000-8100-{index:D10}03",
                "Single Executive",
                1,
                decimal.Round(basePrice * 0.70m, 2),
                6 + (index % 10)));
        }

        return CreateHotel(hotelId, name, city, address, stars, description, roomTypes);
    }

    private static List<Hotel> BuildCuratedHotels() =>
        [
            CreateHotel(
                "01950000-0000-7000-8000-000000000001",
                "Nile Corniche Palace",
                "Cairo",
                "12 Corniche El Nil, Garden City",
                5,
                "Luxury riverfront hotel in central Cairo with panoramic Nile views.",
                [
                    ("01950000-0000-7000-8100-000000000101", "Single", 1, 140.00m, 12),
                    ("01950000-0000-7000-8100-000000000102", "Double", 2, 220.00m, 20),
                    ("01950000-0000-7000-8100-000000000103", "Suite", 4, 420.00m, 6)
                ]),
            CreateHotel(
                "01950000-0000-7000-8000-000000000002",
                "Zamalek Boutique Stay",
                "Cairo",
                "18 Brazil St, Zamalek",
                4,
                "Quiet tree-lined island stay close to galleries and cafes.",
                [
                    ("01950000-0000-7000-8100-000000000201", "Single", 1, 95.00m, 8),
                    ("01950000-0000-7000-8100-000000000202", "Double", 2, 155.00m, 14),
                    ("01950000-0000-7000-8100-000000000203", "Suite", 3, 275.00m, 4)
                ]),
            CreateHotel(
                "01950000-0000-7000-8000-000000000003",
                "Downtown Cairo Inn",
                "Cairo",
                "45 Talaat Harb St, Downtown",
                3,
                "Classic heritage building near Tahrir Square and the Egyptian Museum.",
                [
                    ("01950000-0000-7000-8100-000000000301", "Single", 1, 55.00m, 15),
                    ("01950000-0000-7000-8100-000000000302", "Double", 2, 85.00m, 18)
                ]),
            CreateHotel(
                "01950000-0000-7000-8000-000000000004",
                "Heliopolis Business Hotel",
                "Cairo",
                "90 El Merghany St, Heliopolis",
                4,
                "Modern business property 15 minutes from Cairo International Airport.",
                [
                    ("01950000-0000-7000-8100-000000000401", "Single", 1, 110.00m, 16),
                    ("01950000-0000-7000-8100-000000000402", "Double", 2, 165.00m, 22),
                    ("01950000-0000-7000-8100-000000000403", "Executive Suite", 4, 310.00m, 5)
                ]),
            CreateHotel(
                "01950000-0000-7000-8000-000000000005",
                "Mediterranean Grand Hotel",
                "Alexandria",
                "300 El Geish Rd, San Stefano",
                5,
                "Flagship seafront resort along Alexandria's Mediterranean promenade.",
                [
                    ("01950000-0000-7000-8100-000000000501", "Single", 1, 130.00m, 10),
                    ("01950000-0000-7000-8100-000000000502", "Double", 2, 205.00m, 18),
                    ("01950000-0000-7000-8100-000000000503", "Sea View Suite", 4, 380.00m, 6)
                ]),
            CreateHotel(
                "01950000-0000-7000-8000-000000000006",
                "Stanley Bay Suites",
                "Alexandria",
                "74 Corniche Rd, Stanley",
                4,
                "Spacious coastal suites overlooking Stanley Bridge.",
                [
                    ("01950000-0000-7000-8100-000000000601", "Double", 2, 145.00m, 12),
                    ("01950000-0000-7000-8100-000000000602", "Suite", 4, 260.00m, 7)
                ]),
            CreateHotel(
                "01950000-0000-7000-8000-000000000007",
                "Montaza Garden Lodge",
                "Alexandria",
                "12 Montaza Park Ave",
                3,
                "Affordable family lodge steps away from Montaza Palace gardens.",
                [
                    ("01950000-0000-7000-8100-000000000701", "Single", 1, 60.00m, 10),
                    ("01950000-0000-7000-8100-000000000702", "Double", 2, 95.00m, 14)
                ]),
            CreateHotel(
                "01950000-0000-7000-8000-000000000008",
                "Red Sea Coral Resort",
                "Sharm El Sheikh",
                "1 Peace Rd, Sharks Bay",
                5,
                "All-season Red Sea diving resort with private reef access.",
                [
                    ("01950000-0000-7000-8100-000000000801", "Double", 2, 195.00m, 25),
                    ("01950000-0000-7000-8100-000000000802", "Family Suite", 5, 360.00m, 8)
                ]),
            CreateHotel(
                "01950000-0000-7000-8000-000000000009",
                "Naama Bay Sands",
                "Sharm El Sheikh",
                "22 Naama Bay Promenade",
                4,
                "Lively beachfront hotel in the heart of Naama Bay.",
                [
                    ("01950000-0000-7000-8100-000000000901", "Single", 1, 90.00m, 10),
                    ("01950000-0000-7000-8100-000000000902", "Double", 2, 150.00m, 20),
                    ("01950000-0000-7000-8100-000000000903", "Suite", 4, 290.00m, 5)
                ]),
            CreateHotel(
                "01950000-0000-7000-8000-000000000010",
                "Sinai Reef Retreat",
                "Sharm El Sheikh",
                "8 Hadaba Cliff Rd",
                3,
                "Cozy cliffside retreat popular with snorkelers and budget travelers.",
                [
                    ("01950000-0000-7000-8100-000000001001", "Single", 1, 65.00m, 12),
                    ("01950000-0000-7000-8100-000000001002", "Double", 2, 105.00m, 16)
                ])
        ];

    private static Hotel CreateHotel(
        string id,
        string name,
        string city,
        string address,
        int stars,
        string description,
        IReadOnlyList<(string Id, string Name, int Capacity, decimal PricePerNight, int Count)> roomTypes)
    {
        Result<Hotel> hotelResult = Hotel.Create(
            name,
            Address.Of(city, address),
            stars,
            description,
            HotelId.From(Guid.Parse(id)));

        if (hotelResult.IsFailure)
        {
            throw new InvalidOperationException(
                $"Failed to seed hotel '{name}': {hotelResult.Error!.Message}");
        }

        Hotel hotel = hotelResult.Value!;

        foreach ((string rtId, string rtName, int capacity, decimal pricePerNight, int count) in roomTypes)
        {
            Result<RoomType> roomTypeResult = hotel.AddRoomType(
                rtName,
                capacity,
                Money.Of(pricePerNight),
                count,
                RoomTypeId.From(Guid.Parse(rtId)));

            if (roomTypeResult.IsFailure)
            {
                throw new InvalidOperationException(
                    $"Failed to seed room type '{rtName}' for hotel '{name}': {roomTypeResult.Error!.Message}");
            }
        }

        hotel.ClearDomainEvents();
        return hotel;
    }
}
