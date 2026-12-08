using EventApi.Application.Bookings;
using EventApi.Models.Bookings;
using Microsoft.EntityFrameworkCore;

namespace EventApi.DataAccess
{
    public class BookingRepository : IBookingRepository
    {
        private readonly AppDbContext _context;

        public BookingRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<List<Booking>> GetAllAsync(CancellationToken ct = default) =>
            await _context.Bookings
                .AsNoTracking()
                .AsQueryable()
                .ToListAsync(ct);

        public async Task<List<Booking>> GetByStatusAsync(BookingStatus status, CancellationToken ct = default) =>
            await _context.Bookings
                .AsNoTracking()
                .AsQueryable()
                .Where(b => b.Status == status)
                .ToListAsync(ct);

        public async Task<Booking?> GetByIdAsync(Guid id, CancellationToken ct = default)
        {
            return await _context.Bookings.FirstOrDefaultAsync(b => b.Id == id, ct);
        }

        public async Task<Booking> CreateAsync(Booking booking, CancellationToken ct)
        {
            ArgumentNullException.ThrowIfNull(booking);
            await _context.Bookings.AddAsync(booking, ct);
            return booking;
        }

        public async Task<Booking> UpdateAsync(Booking booking, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(booking);
            _context.Bookings.Update(booking);
            return booking;
        }

        public async Task DeleteAsync(Booking booking, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(booking);
            _context.Bookings.Remove(booking);
        }
    }
}
