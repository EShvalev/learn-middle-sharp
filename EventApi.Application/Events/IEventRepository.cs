using EventApi.Application.Common;
using EventApi.Domain.Events;

namespace EventApi.Application.Events
{
    public interface IEventRepository
    {
        public Task<PaginatedResult<Event>> GetByFiltersAsync(string? title, DateTime? from, DateTime? to, int page, int pageSize, CancellationToken ct = default);
        public Task<Event?> GetByIdAsync(Guid eventId, CancellationToken ct = default);
        public Task<Event> CreateAsync(Event evnt, CancellationToken ct = default);
        public Task DeleteAsync(Event evnt, CancellationToken ct = default);
        public Task<bool> ExistsAsync(Guid eventId, CancellationToken ct = default);
        public Task<bool> TryReserveSeatsAsync(Guid eventId, int count = 1, CancellationToken ct = default);
        public Task<bool> TryReleaseSeatsAsync(Guid eventId, int count = 1, CancellationToken ct = default);
    }
}
