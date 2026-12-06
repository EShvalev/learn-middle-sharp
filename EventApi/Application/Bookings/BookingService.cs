using EventApi.Application.Events;
using EventApi.Application.Exceptions;
using EventApi.DataAccess;
using EventApi.Models.Bookings;

namespace EventApi.Application.Bookings
{
    public class BookingService : IBookingService
    {
        private readonly IEventRepository _eventRepository;
        private readonly IBookingRepository _bookingRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ILogger<BookingService> _logger;

        // По замечанию ревью спринта 4 сделал _bookingLock статическим, чтобы при scoped регистрации сервиса вызовы из разных инстансов разделяли один и тот же локер
        // 19.11.2026: по замечанию из ревью спринта 4 заменил статический lock на синглтон объект IKeyedLockManager

        public BookingService(
            IEventRepository eventRepository,
            IBookingRepository bookingRepository,
            IUnitOfWork unitOfWork,
            ILogger<BookingService> logger
            )
        {
            _eventRepository = eventRepository;
            _bookingRepository = bookingRepository;
            _unitOfWork = unitOfWork;
            _logger = logger;
        }

        public async Task<BookingDto> CreateBookingAsync(Guid eventId, CancellationToken ct = default)
        {
            Booking booking;

            // Заменил lock на транзакцию
            await _unitOfWork.BeginTransactionAsync(ct);
            //using (await _lockManager.AcquireEventLockAsync(eventId, ct))
            try
            {
                var evnt = await _eventRepository.GetByIdAsync(eventId, ct);
                if (evnt == null)
                    throw new NotFoundException($"Событие {eventId} не найдено. Бронирование по нему не создано.");

                //if (!evnt.TryReserveSeats())
                var isReserved = await _eventRepository.TryReserveSeatsAsync(evnt, 1, ct);
                if (!isReserved)
                    throw new NoAvailableSeatsException("Недостаточно свободных мест для этого бронирования");

                booking = Booking.Create(eventId);
                await _bookingRepository.CreateAsync(booking, ct);
                //await _eventRepository.UpdateAsync(evnt, ct);

                await _unitOfWork.SaveChangesAsync(ct);
                await _unitOfWork.CommitTransactionAsync(ct);
            }
            catch
            {
                await _unitOfWork.RollbackTransactionAsync(ct);
                throw;
            }

            _logger.LogInformation("Создано бронирование {0} на событие {1}.", booking.Id, booking.EventId);
            return new BookingDto(booking);
        }

        public async Task<BookingDto> ConfirmBookingAsync(Guid id, CancellationToken ct = default)
        {
            var booking = await _bookingRepository.GetByIdAsync(id, ct);
            if (booking == null)
                throw new NotFoundException($"Бронирование {id} не найдено.");

            booking.Confirm();
            //await _bookingRepository.UpdateAsync(booking, ct);

            await _unitOfWork.SaveChangesAsync(ct);

            return new BookingDto(booking);
        }

        public async Task<BookingDto> RejectBookingAsync(Guid id, CancellationToken ct = default)
        {
            var booking = await _bookingRepository.GetByIdAsync(id, ct);
            if (booking == null)
                throw new NotFoundException($"Бронирование {id} не найдено.");

            // Заменил lock на транзакцию
            await _unitOfWork.BeginTransactionAsync(ct);
            //using (await _lockManager.AcquireEventLockAsync(booking.EventId, ct))
            try
            {
                booking.Reject();

                var evnt = await _eventRepository.GetByIdAsync(booking.EventId, ct);
                if (evnt != null)
                    await _eventRepository.TryReleaseSeatsAsync(evnt, 1, ct);

                //await _bookingRepository.UpdateAsync(booking, ct);
                //await _eventRepository.UpdateAsync(evnt, ct);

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
