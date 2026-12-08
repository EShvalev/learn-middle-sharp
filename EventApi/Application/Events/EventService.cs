using EventApi.Application.Exceptions;
using EventApi.DataAccess;
using EventApi.Models.Events;
using EventApi.Models.Exceptions;

namespace EventApi.Application.Events
{
    public class EventService : IEventService
    {
        private readonly IEventRepository _eventRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ILogger<EventService> _logger;

        public EventService(
            IEventRepository eventRepository,
            IUnitOfWork unitOfWork,
            ILogger<EventService> logger
            )
        {
            _eventRepository = eventRepository;
            _unitOfWork = unitOfWork;
            _logger = logger;
        }

        public async Task<PaginatedResult<EventDto>> GetEventsAsync(string? title, DateTime? from, DateTime? to, int page, int pageSize, CancellationToken ct = default)
        {
            // Выбрасываем исключение, если pageSize <= 0
            if (pageSize <= 0)
                throw new ValidationException(nameof(pageSize), string.Format("Значение должно быть больше 0."));

            // Выбрасываем исключение, если page < 1
            if (page < 1)
                throw new ValidationException(nameof(page), string.Format("Значение должно быть больше 0."));

            var items = await _eventRepository.GetByFiltersAsync(title, from, to, page, pageSize, ct);

            var totalCount = items.Count;

            return new PaginatedResult<EventDto>
            {
                Items = items.Select(e => new EventDto(e)).ToArray(),
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            };
        }

        public async Task<EventDto> GetEventByIdAsync(Guid id, CancellationToken ct = default)
        {
            var evnt = await _eventRepository.GetByIdAsync(id, ct);
            if (evnt == null)
                throw new NotFoundException($"Событие {id} не найдено.");

            return new EventDto(evnt);
        }

        public async Task<EventDto> CreateEventAsync(CreateEventDto dto, CancellationToken ct = default)
        {
            // Валидация инвариантов перенесена в саму модель.
            var evnt = Event.Create(
                title: dto.Title,
                description: dto.Description,
                startAt: dto.StartAt,
                endAt: dto.EndAt,
                totalSeats: dto.TotalSeats,
                withValidation: true
            );

            var created = await _eventRepository.CreateAsync(evnt, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            _logger.LogInformation("Создано событие {EventId}.", created.Id);
            return new EventDto(evnt);
        }

        public async Task<EventDto> UpdateEventAsync(Guid id, UpdateEventDto dto, CancellationToken ct = default)
        {
            var evnt = await _eventRepository.GetByIdAsync(id, ct);
            if (evnt == null)
                throw new NotFoundException($"Событие {id} не найдено.");

            // Валидация инвариантов перенесена в саму модель.
            evnt.Update(
                title: dto.Title,
                description: dto.Description,
                startAt: dto.StartAt,
                endAt: dto.EndAt,
                withValidation: true
            );

            //await _eventRepository.UpdateAsync(evnt, ct); // этот вызов не нужен, событие evnt уже в контексте, изменения через evnt.Update отслеживаются
            await _unitOfWork.SaveChangesAsync(ct);

            _logger.LogInformation("Обновлено событие {EventId}.", id);
            return new EventDto(evnt);
        }

        public async Task DeleteAsync(Guid id, CancellationToken ct = default)
        {
            var evnt = await _eventRepository.GetByIdAsync(id, ct);
            if (evnt == null)
                throw new NotFoundException($"Событие {id} не найдено.");

            await _eventRepository.DeleteAsync(evnt, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            _logger.LogInformation("Удалено событие {EventId}.", id);
        }
    }
}
