using EventApi.DataAсcess;
using EventApi.Models.Bookings;
using Microsoft.EntityFrameworkCore;
using System.Collections.Concurrent;

namespace EventApi.Application.Bookings
{
    public class BookingRepository : IBookingRepository
    {
        private readonly ConcurrentDictionary<Guid, Booking> _bookings = new ConcurrentDictionary<Guid, Booking>();

        private readonly AppDbContext _context;

        public BookingRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<List<Booking>> GetAllAsync(CancellationToken ct = default) =>
            await _context.Bookings
                .AsNoTracking()
                .AsQueryable()
                .ToListAsync();

        public async Task<Booking?> GetByIdAsync(Guid id, CancellationToken ct = default)
        {
            return await _context.Bookings.FirstOrDefaultAsync(b => b.Id == id, ct);
        }

        public async Task<Booking> CreateAsync(Booking booking, CancellationToken ct)
        {
            ArgumentNullException.ThrowIfNull(booking);
            await _context.Bookings.AddAsync(booking, ct);
            await _context.SaveChangesAsync();
            return booking;
        }

        public async Task<Booking> UpdateAsync(Booking booking, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(booking);
            _context.Bookings.Update(booking);
            await _context.SaveChangesAsync();
            return booking;
        }

        public async Task DeleteAsync(Booking booking, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(booking);
            _context.Bookings.Remove(booking);
            await _context.SaveChangesAsync();
        }
    }
}
