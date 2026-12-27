using EventApi.Domain.Bookings;

namespace EventApi.Application.Bookings
{
    public interface IBookingRepository
    {
        public Task<IReadOnlyList<Booking>> GetAllAsync(CancellationToken ct = default);
        public Task<IReadOnlyList<Booking>> GetByStatusAsync(BookingStatus status, CancellationToken ct = default);
        public Task<IReadOnlyList<Booking>> GetActiveByUserIdAsync(Guid userId, CancellationToken ct = default);
        public Task<Booking?> GetByIdAsync(Guid bookingId, CancellationToken ct = default);
        public Task<Booking> CreateAsync(Booking booking, CancellationToken ct = default);
        public Task<Booking> UpdateAsync(Booking booking, CancellationToken ct = default);
        public Task DeleteAsync(Booking booking, CancellationToken ct = default);
    }
}
