using EventApi.Application.Bookings;
using EventApi.Infrastructure.Persistence;
using EventApi.Domain.Bookings;
using Microsoft.EntityFrameworkCore;

namespace EventApi.Infrastructure.Repositories
{
    public class BookingRepository : IBookingRepository
    {
        private readonly AppDbContext _context;

        public BookingRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<IReadOnlyList<Booking>> GetAllAsync(CancellationToken ct = default) =>
            await _context.Bookings
                .AsNoTracking()
                .AsQueryable()
                .ToListAsync(ct);

        public async Task<IReadOnlyList<Booking>> GetByStatusAsync(BookingStatus status, CancellationToken ct = default) =>
            await _context.Bookings
                .AsNoTracking()
                .AsQueryable()
                .Where(b => b.Status == status)
                .ToListAsync(ct);

        public async Task<IReadOnlyList<Booking>> GetActiveByUserIdAsync(Guid userId, CancellationToken ct = default) =>
            await _context.Bookings
                .AsNoTracking()
                .AsQueryable()
                .Where(b => b.UserId == userId && (b.Status == BookingStatus.Pending || b.Status == BookingStatus.Confirmed)) // активные статусы: (Pending, Confirmed)
                .ToListAsync(ct);

        public async Task<Booking?> GetByIdAsync(Guid bookingId, CancellationToken ct = default)
        {
            return await _context.Bookings.FirstOrDefaultAsync(b => b.Id == bookingId, ct);
        }

        public Task<Booking> CreateAsync(Booking booking, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(booking);
            ct.ThrowIfCancellationRequested();

            _context.Bookings.Add(booking);
            return Task.FromResult(booking);
        }

        public Task<Booking> UpdateAsync(Booking booking, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(booking);
            ct.ThrowIfCancellationRequested();

            _context.Bookings.Update(booking);
            return Task.FromResult(booking);
        }

        public Task DeleteAsync(Booking booking, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(booking);
            ct.ThrowIfCancellationRequested();

            _context.Bookings.Remove(booking);
            return Task.CompletedTask;
        }
    }
}
