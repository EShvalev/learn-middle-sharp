using EventApi.Models.Events;

namespace EventApi.Application.Events
{
    public interface IEventRepository
    {
        public Task CreateAsync(Event evnt, CancellationToken ct = default);
        public Task<Event?> GetByIdAsync(Guid id, CancellationToken ct = default);
        public Task UpdateAsync(Guid id, Event evnt, CancellationToken ct = default);
        public Task DeleteAsync(Guid id, CancellationToken ct = default);
        public Task<IEnumerable<Event>> GetAllAsync(CancellationToken ct = default);
    }
}
