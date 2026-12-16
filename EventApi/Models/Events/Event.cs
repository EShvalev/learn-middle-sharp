using EventApi.Models.Bookings;
using EventApi.Models.Exceptions;

namespace EventApi.Models.Events
{
    public class Event
    {
        public Guid Id { get; init; }
        public string Title { get; private set; } = null!;
        public string? Description { get; private set; }
        public DateTime StartAt { get; private set; }
        public DateTime EndAt { get; private set; }
        public int TotalSeats { get; private set; }
        public int AvailableSeats { get; private set; }
        public List<Booking> Bookings { get; private set; } = [];

        private Event() { }

        // Фабричный метод создания/инициализации
        public static Event Create(string? title, string? description, DateTime? startAt, DateTime? endAt, int? totalSeats)
        {
            var errors = new ValidationErrors();
            ValidateCommon(errors, title, startAt, endAt);

            if (!totalSeats.HasValue || totalSeats.Value <= 0)
                errors.Add(nameof(TotalSeats), "Общее количество мест должно быть больше 0.");

            errors.ThrowIfAny();

            var evnt = new Event()
            {
                Id = Guid.NewGuid(),
                Title = title!.Trim(),
                Description = description,
                StartAt = startAt!.Value,
                EndAt = endAt!.Value,
                TotalSeats = totalSeats!.Value,
                AvailableSeats = totalSeats!.Value
            };
            return evnt;
        }

        public Event Update(string? title, string? description = null, DateTime? startAt = null, DateTime? endAt = null)
        {
            var errors = new ValidationErrors();
            ValidateCommon(errors, title, startAt, endAt);

            errors.ThrowIfAny();

            this.Title = title!.Trim()!;
            this.Description = description;
            this.StartAt = startAt!.Value;
            this.EndAt = endAt!.Value;

            return this;
        }

        // Валидация доменных инвариантов, общих для методов создания и изменения
        private static void ValidateCommon(ValidationErrors errors, string? title, DateTime? startAt, DateTime? endAt)
        {
            if (string.IsNullOrWhiteSpace(title))
                errors.Add(nameof(Title), "Заголовок события обязателен.");

            if (!startAt.HasValue)
                errors.Add(nameof(StartAt), "Дата начала события обязательна.");

            if (!endAt.HasValue)
                errors.Add(nameof(EndAt), "Дата окончания события обязательна.");

            if (startAt.HasValue && endAt.HasValue && endAt.Value <= startAt.Value)
                errors.Add(nameof(EndAt), "Дата окончания должна быть позже даты начала события.");
        }

        public bool TryReserveSeats(int count = 1)
        {
            if (count <= 0 || this.AvailableSeats < count)
                return false;

            this.AvailableSeats -= count;

            return true;
        }

        public void ReleaseSeats(int count = 1)
        {
            if (count <= 0)
                return;

            this.AvailableSeats = Math.Max(0, Math.Min(TotalSeats, AvailableSeats + count));
        }
    }
}
