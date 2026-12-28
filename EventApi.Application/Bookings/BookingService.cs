using EventApi.Application.Common;
using EventApi.Application.Events;
using EventApi.Domain.Bookings;
using EventApi.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace EventApi.Application.Bookings
{
    public class BookingService : IBookingService
    {
        private readonly IEventRepository _eventRepository;
        private readonly IBookingRepository _bookingRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUser _currentUser;
        private readonly ILogger<BookingService> _logger;

        private const int ActiveBookingPerUserLimit = 10;

        public BookingService(
            IEventRepository eventRepository,
            IBookingRepository bookingRepository,
            IUnitOfWork unitOfWork,
            ICurrentUser currentUser,
            ILogger<BookingService> logger
            )
        {
            _eventRepository = eventRepository;
            _bookingRepository = bookingRepository;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _logger = logger;
        }

        public async Task<BookingDto> CreateBookingAsync(Guid eventId, CancellationToken ct = default)
        {
            Booking booking;

            // Метод GetRequiredUserId выбрасывает исключение если пользователь не аутентифицирован, т.е. дальнейшие проверки на не null не нужны.
            var userId = _currentUser.GetRequiredUserId();

            // Помещаем данную операцию в транзакцию
            await _unitOfWork.BeginTransactionAsync(ct);
            try
            {
                // Запрашиваем само событие, т.к. далее нужно проверять его дату
                var evnt = await _eventRepository.GetByIdAsync(eventId, ct);
                var isFound = evnt != null; //await _eventRepository.ExistsAsync(eventId, ct);
                if (!isFound)
                    throw new NotFoundException($"Событие {eventId} не найдено. Бронирование по нему не создано.");

                if (evnt!.StartAt <= DateTime.UtcNow)
                    throw new BookingPastEventException($"Нельзя забронировать место на прошедшее событие.");

                var userActiveBookings = await _bookingRepository.GetActiveByUserIdAsync(userId, ct);
                if (userActiveBookings.Count >= ActiveBookingPerUserLimit)
                    throw new BookingLimitException($"Текущий пользователь '{userId}' достиг лимита активных бронирований {ActiveBookingPerUserLimit}.");

                var isReserved = await _eventRepository.TryReserveSeatsAsync(eventId, 1, ct);
                if (!isReserved)
                    throw new NoAvailableSeatsException("Недостаточно свободных мест для этого бронирования");

                booking = Booking.Create(eventId, userId);
                await _bookingRepository.CreateAsync(booking, ct);

                await _unitOfWork.SaveChangesAsync(ct);
                await _unitOfWork.CommitTransactionAsync(ct);
            }
            catch
            {
                await _unitOfWork.RollbackTransactionAsync(ct);
                throw;
            }

            _logger.LogInformation("Создано бронирование {BookingId} на событие {EventId}.", booking.Id, booking.EventId);
            return new BookingDto(booking);
        }

        public async Task<BookingDto> ConfirmBookingAsync(Guid id, CancellationToken ct = default)
        {
            var booking = await _bookingRepository.GetByIdAsync(id, ct);
            if (booking == null)
                throw new NotFoundException($"Бронирование {id} не найдено.");

            booking.Confirm();

            await _unitOfWork.SaveChangesAsync(ct);

            return new BookingDto(booking);
        }

        public async Task<BookingDto> RejectBookingAsync(Guid id, CancellationToken ct = default)
        {
            var booking = await _bookingRepository.GetByIdAsync(id, ct);
            if (booking == null)
                throw new NotFoundException($"Бронирование {id} не найдено.");

            // Помещаем данную операцию в транзакцию
            await _unitOfWork.BeginTransactionAsync(ct);
            try
            {
                booking.Reject();

                var isFound = await _eventRepository.ExistsAsync(booking.EventId, ct);
                if (isFound)
                    await _eventRepository.TryReleaseSeatsAsync(booking.EventId, 1, ct);

                await _unitOfWork.SaveChangesAsync(ct);
                await _unitOfWork.CommitTransactionAsync(ct);
            }
            catch
            {
                await _unitOfWork.RollbackTransactionAsync(ct);
                throw;
            }

            return new BookingDto(booking);
        }

        public async Task<BookingDto> CancelBookingAsync(Guid id, CancellationToken ct = default)
        {
            // Метод GetRequiredUserId выбрасывает исключение если пользователь не аутентифицирован, т.е. дальнейшие проверки на не null не нужны.
            var userId = _currentUser.GetRequiredUserId();

            var booking = await _bookingRepository.GetByIdAsync(id, ct);
            if (booking == null)
                throw new NotFoundException($"Бронирование {id} не найдено.");

            // Поверяем принадлежность бронирования
            if (booking.UserId != userId && !_currentUser.IsAdmin)
                throw new PermissionDeniedException("Для отмены чужого бронирования необходимы права администратора.");

            // Помещаем данную операцию в транзакцию
            await _unitOfWork.BeginTransactionAsync(ct);
            try
            {
                booking.Cancel();

                var isFound = await _eventRepository.ExistsAsync(booking.EventId, ct);
                if (isFound)
                    await _eventRepository.TryReleaseSeatsAsync(booking.EventId, 1, ct);

                await _unitOfWork.SaveChangesAsync(ct);
                await _unitOfWork.CommitTransactionAsync(ct);
            }
            catch
            {
                await _unitOfWork.RollbackTransactionAsync(ct);
                throw;
            }

            return new BookingDto(booking);
        }

        public async Task<BookingDto> GetBookingByIdAsync(Guid id, CancellationToken ct = default)
        {
            var booking = await _bookingRepository.GetByIdAsync(id, ct);
            if (booking == null)
                throw new NotFoundException(string.Format("Бронирование {0} не найдено.", id));

            return new BookingDto(booking);
        }

        public async Task<List<BookingDto>> GetBookingsAsync(CancellationToken ct = default)
        {
            // Список всех бронирований
            var bookings = await _bookingRepository.GetAllAsync(ct);
            var dtos = bookings.Select(b => new BookingDto(b))
                .ToList();

            return dtos;
        }
    }
}
