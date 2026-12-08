using EventApi.Application;
using EventApi.Application.Events;
using EventApi.Models.Events;
using Microsoft.EntityFrameworkCore;
using System.Reflection;

namespace EventApi.DataAccess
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
                .AsQueryable();

            // По замечанию из ревью 2 спринта, не применяем этот фильтр также если строка пустая
            if (!string.IsNullOrEmpty(title))
                query = query.Where(e => e.Title.ToLower().Contains(title.ToLower()));

            if (from.HasValue)
                query = query.Where(e => e.StartAt >= from.Value);

            if (to.HasValue)
                query = query.Where(e => e.StartAt <= to.Value); // bugfix: была ошибка, проверялось условие по e.EndAt - исправлено (+1 тест + README fixes)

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

        public async Task<Event?> GetByIdAsync(Guid id, CancellationToken ct = default)
        {
            return await _context.Events.FirstOrDefaultAsync(e => e.Id == id, ct);
        }

        public async Task<Event> CreateAsync(Event evnt, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(evnt);
            await _context.Events.AddAsync(evnt, ct);
            return evnt;
        }

        public async Task DeleteAsync(Event evnt, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(evnt);
            _context.Events.Remove(evnt);
        }

        public async Task<bool> TryReserveSeatsAsync(Event evnt, int count = 1, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(evnt);

            var updatedRows = await _context.Events
            .Where(e => e.Id == evnt.Id && e.AvailableSeats >= count)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(e => e.AvailableSeats, e => e.AvailableSeats - count),
                ct);
            return updatedRows > 0;
        }

        public async Task<bool> TryReleaseSeatsAsync(Event evnt, int count = 1, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(evnt);

            var updatedRows = await _context.Events
            .Where(e => e.Id == evnt.Id && e.AvailableSeats + count <= e.TotalSeats)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(e => e.AvailableSeats, e => e.AvailableSeats + count),
                ct);
            return updatedRows > 0;
        }
    }
}