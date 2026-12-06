using Microsoft.EntityFrameworkCore;
using EventApi.DataAccess;
using EventApi.Models.Events;

namespace EventApi.Application.Events
{
    public class EventRepository : IEventRepository
    {
        private readonly AppDbContext _context;

        public EventRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<int> GetTotalCountAsync(CancellationToken ct = default) => await _context.Events.CountAsync();

        public async Task<List<Event>> GetAllAsync(CancellationToken ct = default) =>
            await _context.Events
                .AsNoTracking()
                .AsQueryable()
                .OrderBy(e => e.Id)
                .ToListAsync();

        public async Task<List<Event>> GetByFiltersAsync(string? title, DateTime? from, DateTime? to, int page, int pageSize, CancellationToken ct = default)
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
                query = query.Where(e => e.StartAt <= to.Value); // bugfix: была ошибка, проверялось условие по e.EndAt - исправлено (+1 тест + README fixes)

            return await query
                .OrderBy(e => e.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(ct);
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

        public async Task<Event> UpdateAsync(Event evnt, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(evnt);
            _context.Events.Update(evnt);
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