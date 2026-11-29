namespace BookingHub.Application.Common.Caching;

public static class HotelCacheKeys
{
    public static string For(Guid hotelId) => $"hotel:{hotelId:D}";
}
