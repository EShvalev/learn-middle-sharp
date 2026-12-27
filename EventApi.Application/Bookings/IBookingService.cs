namespace EventApi.Application.Bookings
{
    public interface IBookingService
    {
        public Task<BookingDto> CreateBookingAsync(Guid eventId, CancellationToken ct = default);
        public Task<BookingDto> GetBookingByIdAsync(Guid id, CancellationToken ct = default);
        public Task<BookingDto> ConfirmBookingAsync(Guid id, CancellationToken ct = default);
        public Task<BookingDto> RejectBookingAsync(Guid id, CancellationToken ct = default);
        public Task<BookingDto> CancelBookingAsync(Guid id, CancellationToken ct = default);
        public Task<List<BookingDto>> GetBookingsAsync(CancellationToken ct = default);
    }
}
