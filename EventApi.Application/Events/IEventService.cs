using EventApi.Application.Common;
using EventApi.Domain.Events;

namespace EventApi.Application.Events
{
    public interface IEventService
    {
        public Task<PaginatedResult<EventDto>> GetEventsAsync(string? title, DateTime? from, DateTime? to, int page, int pageSize, CancellationToken ct = default);
        public Task<EventDto> GetEventByIdAsync(Guid id, CancellationToken ct = default);
        public Task<EventDto> CreateEventAsync(CreateEventDto dto, CancellationToken ct = default);
        public Task<EventDto> UpdateEventAsync(Guid id, UpdateEventDto dto, CancellationToken ct = default);
        public Task DeleteAsync(Guid id, CancellationToken ct = default);
    }
}
