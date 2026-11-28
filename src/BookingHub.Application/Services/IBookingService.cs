using BookingHub.Application.Common;
using BookingHub.Application.Dtos;

namespace BookingHub.Application.Services;

public interface IBookingService
{
    Task<Result<BookingResponse>> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<BookingResponse>> CreateAsync(
        CreateBookingRequest request,
        CancellationToken cancellationToken);

    Task<Result<BookingResponse>> CancelAsync(Guid id, CancellationToken cancellationToken);
}
