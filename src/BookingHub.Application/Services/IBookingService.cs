using BookingHub.Application.Dtos;
using BookingHub.Domain.Primitives;

namespace BookingHub.Application.Services;

public interface IBookingService
{
    Task<Result<BookingResponse>> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<BookingResponse>> CreateAsync(
        CreateBookingRequest request,
        CancellationToken cancellationToken);

    Task<Result<BookingResponse>> CancelAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<BookingResponse>> CompleteAsync(Guid id, CancellationToken cancellationToken);
}
