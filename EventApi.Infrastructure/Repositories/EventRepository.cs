using EventApi.Application.Common;
using EventApi.Application.Events;
using EventApi.Infrastructure.Persistence;
using EventApi.Domain.Events;
using Microsoft.EntityFrameworkCore;

namespace EventApi.Infrastructure.Repositories
{
    public class EventRepository : IEventRepository
    {
        private readonly AppDbContext _context;

        public EventRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<PaginatedResult<Event>> GetByFiltersAsync(string? title, DateTime? from, DateTime? to, int page, int pageSize, CancellationToken ct = default)
        {
            var query = _context.Events
                .AsNoTracking()
                .AsQueryable();

            // По замечанию из ревью 2 спринта, не применяем этот фильтр также если строка пустая
            if (!string.IsNullOrEmpty(title))
                query = query.Where(e => e.Title.ToLower().Contains(title.ToLower()));

            if (from.HasValue)
                query = query.Where(e => e.StartAt >= from.Value);

            if (to.HasValue)
                query = query.Where(e => e.StartAt <= to.Value);

            var totalCount = await query.CountAsync(ct);

            var items = await query
                .OrderBy(e => e.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(ct);

            return new PaginatedResult<Event>
            {
                Items = items.ToArray(),
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            };
        }

        public async Task<Event?> GetByIdAsync(Guid eventId, CancellationToken ct = default)
        {
            return await _context.Events.FirstOrDefaultAsync(e => e.Id == eventId, ct);
        }

        public Task<Event> CreateAsync(Event evnt, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(evnt);
            ct.ThrowIfCancellationRequested();

            _context.Events.Add(evnt);
            return Task.FromResult(evnt);
        }

        public Task DeleteAsync(Event evnt, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(evnt);
            ct.ThrowIfCancellationRequested();

            _context.Events.Remove(evnt);
            return Task.CompletedTask;
        }

        public async Task<bool> ExistsAsync(Guid eventId, CancellationToken ct)
        {
            return await _context.Events.AnyAsync(e => e.Id == eventId, ct);
        }

        public async Task<bool> TryReserveSeatsAsync(Guid eventId, int count = 1, CancellationToken ct = default)
        {
            var updatedRows = await _context.Events
            .Where(e => e.Id == eventId && e.AvailableSeats >= count)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(e => e.AvailableSeats, e => e.AvailableSeats - count),
                ct);
            return updatedRows > 0;
        }

        public async Task<bool> TryReleaseSeatsAsync(Guid eventId, int count = 1, CancellationToken ct = default)
        {
            var updatedRows = await _context.Events
            .Where(e => e.Id == eventId && e.AvailableSeats + count <= e.TotalSeats)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(e => e.AvailableSeats, e => e.AvailableSeats + count),
                ct);
            return updatedRows > 0;
        }
    }
}