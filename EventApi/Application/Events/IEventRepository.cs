using EventApi.Models.Events;

namespace EventApi.Application.Events
{
    public interface IEventRepository
    {
        public Task<int> GetTotalCountAsync(CancellationToken ct = default);
        public Task<List<Event>> GetAllAsync(CancellationToken ct = default);
        public Task<List<Event>> GetByFiltersAsync(string? title, DateTime? from, DateTime? to, int page, int pageSize, CancellationToken ct = default);
        public Task<Event?> GetByIdAsync(Guid id, CancellationToken ct = default);
        public Task<Event> CreateAsync(Event evnt, CancellationToken ct = default);
        public Task<Event> UpdateAsync(Event evnt, CancellationToken ct = default);
        public Task DeleteAsync(Event evnt, CancellationToken ct = default);
    }
}
