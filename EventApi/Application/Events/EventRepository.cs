using Microsoft.EntityFrameworkCore;
using EventApi.DataAсcess;
using EventApi.Models.Events;
using EventApi.Application.Exceptions;

namespace EventApi.Application.Events
{
    public class EventRepository : IEventRepository
    {
        private readonly AppDbContext _dbContext;

        public EventRepository(
            AppDbContext appDbContext
            )
        {
            _dbContext = appDbContext;
        }

        public async Task CreateAsync(Event evnt, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(evnt);

            if (await _dbContext.Events.FirstOrDefaultAsync(e => e.Id == evnt.Id, ct) != null)
            {
                throw new InvalidOperationException($"Событие с ID {evnt.Id} уже существует.");
            }

            await _dbContext.Events.AddAsync(evnt, ct);
        }

        public async Task<Event?> GetByIdAsync(Guid id, CancellationToken ct = default)
        {
            return await _dbContext.Events.FirstOrDefaultAsync(e => e.Id == id, ct);
        }

        public async Task UpdateAsync(Guid id, Event evnt, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(evnt);

            if (await _dbContext.Events.FirstOrDefaultAsync(e => e.Id == id, ct) == null)
                throw new NotFoundException($"Событие {id} не найдено.");

            _dbContext.Events.Update(evnt);
        }

        public async Task DeleteAsync(Guid id, CancellationToken ct = default)
        {
            Event? evnt = await _dbContext.Events.FirstOrDefaultAsync(e => e.Id == id, ct);
            if (evnt == null)
                throw new NotFoundException($"Событие {id} не найдено.");

            _dbContext.Events.Remove(evnt);
        }

        public async Task<IEnumerable<Event>> GetAllAsync(CancellationToken ct = default) =>
            _dbContext.Events
                .AsNoTracking()
                .AsQueryable()
                .OrderBy(e => e.Id);
    }
}