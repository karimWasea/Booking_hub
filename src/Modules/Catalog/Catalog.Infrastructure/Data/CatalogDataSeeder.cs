using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.BuildingBlocks.Infrastructure.Persistence;
using BookingHub.Modules.Catalog.Domain.Entities;
using BookingHub.Modules.Catalog.Domain.Identifiers;
using BookingHub.Modules.Catalog.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace BookingHub.Modules.Catalog.Infrastructure.Data;

public sealed class CatalogDataSeeder(CatalogDbContext dbContext) : IModuleDataSeeder
{
    public int Order => 10;

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (await dbContext.Hotels.AnyAsync(cancellationToken))
        {
            return;
        }

        List<Hotel> hotels =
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

        dbContext.Hotels.AddRange(hotels);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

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
