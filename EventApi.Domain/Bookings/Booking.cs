using EventApi.Domain.Events;
using EventApi.Domain.Exceptions;
using EventApi.Domain.Users;

namespace EventApi.Domain.Bookings
{
    public class Booking
    {
        public Guid Id { get; init; }
        public Guid EventId { get; init; }
        public Guid UserId { get; init; }
        public BookingStatus Status { get; private set; }
        public DateTime CreatedAt { get; init; }
        public DateTime? ProcessedAt { get; private set; }
        public Event Event { get; private set; } = null!;
        public User User { get; private set; } = null!;

        private Booking() { }

        // Фабричный метод создания/инициализации
        public static Booking Create(Guid eventId, Guid userId)
        {
            var booking = new Booking()
            {
                Id = Guid.NewGuid(),
                EventId = eventId,
                UserId = userId,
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

        public void Cancel()
        {
            if (Status is BookingStatus.Rejected or BookingStatus.Cancelled)
                throw new BookingStatusException(string.Format("Данный переход между статусами бронирования запрещен: текущий {0}, новый {1}.", nameof(Status), nameof(BookingStatus.Rejected)));

            Status = BookingStatus.Cancelled;
            ProcessedAt = DateTime.UtcNow;
        }
    }
}
