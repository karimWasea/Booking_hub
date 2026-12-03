using BookingHub.BuildingBlocks.Application.Abstractions.Caching;
using BookingHub.BuildingBlocks.Application.Abstractions.Persistence;
using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.Modules.Booking.Contracts;
using BookingHub.Modules.Catalog.Application.Abstractions;
using BookingHub.Modules.Catalog.Application.Events;
using BookingHub.Modules.Catalog.Application.Features.Hotels.AddRoomType;
using BookingHub.Modules.Catalog.Application.Features.Hotels.ChangeRoomTypePrice;
using BookingHub.Modules.Catalog.Application.Features.Hotels.CreateHotel;
using BookingHub.Modules.Catalog.Application.Features.Hotels.DeleteHotel;
using BookingHub.Modules.Catalog.Application.Features.Hotels.UpdateHotel;
using BookingHub.Modules.Catalog.Domain.Entities;
using BookingHub.Modules.Catalog.Domain.Events;
using BookingHub.Modules.Catalog.Domain.Identifiers;
using BookingHub.Modules.Catalog.Domain.ValueObjects;
using Shouldly;

namespace Catalog.UnitTests;

public sealed class CatalogDomainAndApplicationTests
{
    private sealed class InMemoryHotelRepo : IHotelRepository
    {
        public Dictionary<HotelId, Hotel> Store { get; } = [];
        public List<HotelId> Removed { get; } = [];

        public Task<Hotel?> GetByIdForUpdateAsync(HotelId id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Store.GetValueOrDefault(id));

        public Task<Hotel?> GetByIdWithRoomTypesForUpdateAsync(HotelId id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Store.GetValueOrDefault(id));

        public Task AddAsync(Hotel hotel, CancellationToken cancellationToken = default)
        {
            Store[hotel.Id] = hotel;
            return Task.CompletedTask;
        }

        public void Remove(Hotel hotel)
        {
            Store.Remove(hotel.Id);
            Removed.Add(hotel.Id);
        }
    }

    private sealed class FakeBookingApi(bool hasBookings) : IBookingApi
    {
        public Task<bool> HasBookingsForHotelAsync(Guid hotelId, CancellationToken cancellationToken = default) =>
            Task.FromResult(hasBookings);
    }

    private sealed class FakeCatalogUow : ICatalogUnitOfWork
    {
        public int SaveCount { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCount++;
            return Task.FromResult(1);
        }

        public Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class RecordingCacheInvalidator : ICacheInvalidator
    {
        public List<string> RemovedKeys { get; } = [];

        public ValueTask RemoveAsync(string key, CancellationToken cancellationToken = default)
        {
            RemovedKeys.Add(key);
            return ValueTask.CompletedTask;
        }
    }

    [Fact]
    public void HotelAggregate_EnforcesInvariantsAndRaisesDomainEvents()
    {
        Result<Hotel> invalidStars = Hotel.Create("Bad Hotel", Address.Of("Cairo", "1 St"), 6);
        invalidStars.IsFailure.ShouldBeTrue();
        invalidStars.Error!.Code.ShouldBe("Hotel.InvalidStars");

        Result<Hotel> valid = Hotel.Create("Nile Palace", Address.Of("Cairo", "12 Corniche"), 5);
        valid.IsSuccess.ShouldBeTrue();
        Hotel hotel = valid.Value!;
        hotel.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<HotelCreatedDomainEvent>();

        Result<RoomType> rt1 = hotel.AddRoomType("Deluxe", 2, Money.Of(150m), 5);
        rt1.IsSuccess.ShouldBeTrue();

        Result<RoomType> dup = hotel.AddRoomType("deluxe", 2, Money.Of(160m), 2);
        dup.IsFailure.ShouldBeTrue();
        dup.Error!.Type.ShouldBe(ErrorType.Conflict);
        dup.Error.Code.ShouldBe("Hotel.DuplicateRoomType");

        Result<RoomType> priceChanged = hotel.ChangeRoomTypePrice(rt1.Value!.Id, Money.Of(210m));
        priceChanged.IsSuccess.ShouldBeTrue();
        priceChanged.Value!.PricePerNight.Amount.ShouldBe(210m);
        hotel.DomainEvents.OfType<RoomTypePriceChangedDomainEvent>().ShouldHaveSingleItem();
    }

    [Fact]
    public void MoneyAndAddress_ValidateCurrenciesAndFields()
    {
        Money usd = Money.Of(100m, "usd");
        Money eur = Money.Of(50m, "EUR");

        usd.Currency.ShouldBe("USD");
        usd.TryAdd(eur).IsFailure.ShouldBeTrue();
        (usd + Money.Of(25.5m, "USD")).Amount.ShouldBe(125.50m);

        Address.Create("", "Street").IsFailure.ShouldBeTrue();
        Address.Create("Cairo", "").IsFailure.ShouldBeTrue();
        Address.Of("Cairo", "12 Corniche").ToString().ShouldBe("12 Corniche, Cairo");
    }

    [Fact]
    public async Task DeleteHotel_UsesBookingContractGuard_AndInvalidatesCache()
    {
        InMemoryHotelRepo repo = new();
        Hotel hotel = Hotel.Create("Booked Inn", Address.Of("Cairo", "10 St"), 4).Value!;
        await repo.AddAsync(hotel);

        FakeCatalogUow uow = new();
        RecordingCacheInvalidator cache = new();

        DeleteHotelCommandHandler blockedHandler = new(repo, new FakeBookingApi(hasBookings: true), uow, cache, TimeProvider.System);
        Result blocked = await blockedHandler.Handle(new DeleteHotelCommand(hotel.Id.Value), CancellationToken.None);
        blocked.IsFailure.ShouldBeTrue();
        blocked.Error!.Code.ShouldBe("Hotel.HasBookings");
        repo.Removed.ShouldBeEmpty();

        DeleteHotelCommandHandler allowedHandler = new(repo, new FakeBookingApi(hasBookings: false), uow, cache, TimeProvider.System);
        Result allowed = await allowedHandler.Handle(new DeleteHotelCommand(hotel.Id.Value), CancellationToken.None);
        allowed.IsSuccess.ShouldBeTrue();
        repo.Removed.ShouldContain(hotel.Id);
        cache.RemovedKeys.ShouldContain(HotelCacheKeys.For(hotel.Id.Value));
        hotel.DomainEvents.OfType<HotelDeletedDomainEvent>().ShouldHaveSingleItem();
    }

    [Fact]
    public async Task CreateUpdateAndRoomTypeCommands_PersistAndInvalidateCache()
    {
        InMemoryHotelRepo repo = new();
        FakeCatalogUow uow = new();
        RecordingCacheInvalidator cache = new();

        CreateHotelCommandHandler createHandler = new(repo, uow, TimeProvider.System);
        Result<Guid> created = await createHandler.Handle(
            new CreateHotelCommand("Oasis", "Alexandria", "1 Corniche", 4, "Sea view"),
            CancellationToken.None);
        created.IsSuccess.ShouldBeTrue();

        UpdateHotelCommandHandler updateHandler = new(repo, uow, cache, TimeProvider.System);
        Result<Guid> updated = await updateHandler.Handle(
            new UpdateHotelCommand(created.Value, "Royal Oasis", "Alexandria", "2 Corniche", 5, "Upgraded"),
            CancellationToken.None);
        updated.IsSuccess.ShouldBeTrue();
        cache.RemovedKeys.ShouldContain(HotelCacheKeys.For(created.Value));

        AddRoomTypeCommandHandler addRtHandler = new(repo, uow, cache, TimeProvider.System);
        Result<Guid> rtCreated = await addRtHandler.Handle(
            new AddRoomTypeCommand(created.Value, "Suite", 4, 300m, 3),
            CancellationToken.None);
        rtCreated.IsSuccess.ShouldBeTrue();

        ChangeRoomTypePriceCommandHandler priceHandler = new(repo, uow, cache, TimeProvider.System);
        Result<Guid> repriced = await priceHandler.Handle(
            new ChangeRoomTypePriceCommand(created.Value, rtCreated.Value, 350m),
            CancellationToken.None);
        repriced.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void CatalogDomainEventMapper_MapsAllCatalogEvents()
    {
        CatalogDomainEventMapper mapper = new();
        Hotel hotel = Hotel.Create("Mapper Hotel", Address.Of("Cairo", "1 St"), 4).Value!;
        hotel.AddRoomType("Single", 1, Money.Of(90m), 4);
        hotel.MarkDeleted();

        foreach (IDomainEvent domainEvent in hotel.DomainEvents)
        {
            mapper.TryMap(domainEvent).ShouldNotBeNull();
        }
    }
}
