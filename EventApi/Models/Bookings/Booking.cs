using EventApi.Models.Events;
using EventApi.Models.Exceptions;

namespace EventApi.Models.Bookings
{
    public class Booking
    {
        public Guid Id { get; init; }
        public Guid EventId { get; init; }
        public BookingStatus Status { get; private set; }
        public DateTime CreatedAt { get; init; }
        public DateTime? ProcessedAt { get; private set; }
        public Event Event { get; private set; } = null!;

        private Booking() { }

        // Фабричный метод создания/инициализации
        public static Booking Create(Guid eventId)
        {
            var booking = new Booking()
            {
                Id = Guid.NewGuid(),
                EventId = eventId,
                Status = BookingStatus.Pending,
                CreatedAt = DateTime.UtcNow
            };
            return booking;
        }

        public void Confirm()
        {
            if (Status != BookingStatus.Pending)
                throw new BookingStatusException(string.Format("Данный переход между статусами бронирования запрещен: текущий {0}, новый {1}.", nameof(Status), nameof(BookingStatus.Confirmed)));

            Status = BookingStatus.Confirmed;
            ProcessedAt = DateTime.UtcNow;
        }

        public void Reject()
        {
            if (Status == BookingStatus.Rejected)
                throw new BookingStatusException(string.Format("Данный переход между статусами бронирования запрещен: текущий {0}, новый {1}.", nameof(Status), nameof(BookingStatus.Rejected)));

            Status = BookingStatus.Rejected;
            ProcessedAt = DateTime.UtcNow;
        }
    }
}
