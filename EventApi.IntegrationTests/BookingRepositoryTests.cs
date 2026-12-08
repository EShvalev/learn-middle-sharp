using EventApi.Application.Bookings;
using EventApi.Application.Events;
using EventApi.DataAccess;
using EventApi.Models.Bookings;
using EventApi.Models.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace EventApi.IntegrationTests
{
    [Collection("GlobalCollection")]
    public class BookingRepositoryTests : IDisposable
    {
        private readonly EventApiFixture _fixture;
        private readonly IServiceProvider _serviceProvider;
        private readonly IServiceScope _scope;
        private readonly IEventRepository _eventRepo;
        private readonly IBookingRepository _bookingRepo;
        private readonly IUnitOfWork _unitOfWork;
        private readonly Guid _zeroGuid;


        public BookingRepositoryTests(EventApiFixture fixture)
        {
            _fixture = fixture;
            _serviceProvider = fixture.serviceProvider;

            _scope = _serviceProvider.CreateScope();
            _eventRepo = _scope.ServiceProvider.GetRequiredService<IEventRepository>();
            _bookingRepo = _scope.ServiceProvider.GetRequiredService<IBookingRepository>();
            _unitOfWork = _scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            _zeroGuid = fixture.zeroGuid;
        }

        public void Dispose()
        {
            _scope.Dispose();
        }

        public static DateTime ToUtcDateTime(string dateTime) => EventApiFixture.ToUtcDateTime(dateTime);

        // Вспомогательный метод: создает тестовое событие.
        private async Task<Event> CreateTestEvent(IEventRepository eventRepo, IUnitOfWork unitOfWork,
            string? title, string? description, string? startAt, string? endAt, int? totalSeats)
        {
            var evnt = Event.Create(
                title: title,
                description: description,
                startAt: !string.IsNullOrEmpty(startAt) ? DateTimeOffset.Parse(startAt).UtcDateTime : null,
                endAt: !string.IsNullOrEmpty(endAt) ? DateTimeOffset.Parse(endAt).UtcDateTime : null,
                totalSeats: totalSeats,
                withValidation: true
            );

            await eventRepo.CreateAsync(evnt);
            await unitOfWork.SaveChangesAsync();

            return evnt;
        }

        [Fact]
        public async Task CreateBooking_ExistingEvent_ReturnsIdAndCorrectStatus()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();

            var evnt = Event.Create(
                title: "Тестовое событие",
                description: "описание...",
                startAt: ToUtcDateTime("2026-12-10T12:00+3:00"),
                endAt: ToUtcDateTime("2026-12-10T15:00+3:00"),
                totalSeats: 20,
                withValidation: true
            );
            var booking = Booking.Create(evnt.Id);

            // Act
            await _eventRepo.CreateAsync(evnt);
            await _bookingRepo.CreateAsync(booking);
            await _unitOfWork.SaveChangesAsync();

            // Assert
            await using var verifyCtx = _fixture.CreateScopedContext();
            var bookingRepo = verifyCtx.Scope.ServiceProvider.GetRequiredService<IBookingRepository>();
            var saved = await bookingRepo.GetByIdAsync(booking.Id);

            Assert.NotNull(saved);
            Assert.Equal(BookingStatus.Pending, saved.Status);
        }

        [Fact]
        public async Task CreateBooking_NotExistingEvent_ThrowsDbUpdateException()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();

            var evnt = Event.Create(
                title: "Тестовое событие",
                description: "описание...",
                startAt: ToUtcDateTime("2026-12-10T12:00+3:00"),
                endAt: ToUtcDateTime("2026-12-10T15:00+3:00"),
                totalSeats: 20,
                withValidation: true
            );
            var booking = Booking.Create(evnt.Id);

            // Событие создано в памяти, но не в БД. Создаем на него бронирование и пытаемся сохранить в БД.
            await _bookingRepo.CreateAsync(booking);

            // Act & Assert
            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => _unitOfWork.SaveChangesAsync());

            // Assert
            Assert.Equal(typeof(DbUpdateException), exception.GetType());
            Assert.NotNull(exception.InnerException);
            Assert.Equal(typeof(PostgresException), exception.InnerException.GetType());
            Assert.Contains("violates foreign key constraint", exception.InnerException.Message);
        }

        [Fact]
        public async Task CreateBooking_IfBookingIsNull_ThrowsArgumentNullException()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();

            var evnt = Event.Create(
                title: "Тестовое событие",
                description: "описание...",
                startAt: ToUtcDateTime("2026-12-10T12:00+3:00"),
                endAt: ToUtcDateTime("2026-12-10T15:00+3:00"),
                totalSeats: 20,
                withValidation: true
            );
            Booking booking = null!;

            // Act & Assert
            var exception = await Assert.ThrowsAsync<ArgumentNullException>(() => _bookingRepo.CreateAsync(booking));
        }

        [Fact]
        public async Task GetAllBookings_AfterCreateBookings_ReturnsCorrectCount()
        {
            await _fixture.ResetDatabaseAsync();

            var evnt = await CreateTestEvent(
                eventRepo: _eventRepo,
                unitOfWork: _unitOfWork,
                title: "Тестовое событие",
                description: "описание...",
                startAt: "2026-12-10T12:00+3:00",
                endAt: "2026-12-10T15:00+3:00",
                totalSeats: 20
            );
            var count = 5;
            for (int i = 0; i < count; i++)
                await _bookingRepo.CreateAsync(Booking.Create(evnt.Id));
            await _unitOfWork.SaveChangesAsync();

            // Act
            await using var verifyCtx = _fixture.CreateScopedContext();
            var bookingRepo = verifyCtx.Scope.ServiceProvider.GetRequiredService<IBookingRepository>();
            var bookings = await bookingRepo.GetAllAsync();

            // Assert
            Assert.NotEmpty(bookings);
            Assert.Equal(count, bookings.Count);
        }

        [Fact]
        public async Task GetBookingsByStatus_AfterCreateBookings_ReturnsCorrectCount()
        {
            await _fixture.ResetDatabaseAsync();

            var evnt = await CreateTestEvent(
                eventRepo: _eventRepo,
                unitOfWork: _unitOfWork,
                title: "Тестовое событие",
                description: "описание...",
                startAt: "2026-12-10T12:00+3:00",
                endAt: "2026-12-10T15:00+3:00",
                totalSeats: 20
            );
            var count = 10;
            for (int i = 0; i < count; i++)
            {
                var booking = Booking.Create(evnt.Id);
                if (i % 2 == 0)
                    booking.Confirm();
                else
                    booking.Reject();
                await _bookingRepo.CreateAsync(booking);
            }
            await _unitOfWork.SaveChangesAsync();

            // Act
            await using var verifyCtx = _fixture.CreateScopedContext();
            var bookingRepo = verifyCtx.Scope.ServiceProvider.GetRequiredService<IBookingRepository>();
            var pending = await bookingRepo.GetByStatusAsync(BookingStatus.Pending);
            var confirmed = await bookingRepo.GetByStatusAsync(BookingStatus.Confirmed);
            var rejected = await bookingRepo.GetByStatusAsync(BookingStatus.Rejected);

            // Assert
            Assert.Empty(pending);
            Assert.NotEmpty(confirmed);
            Assert.NotEmpty(rejected);
            Assert.Equal(count / 2, confirmed.Count);
            Assert.Equal(count / 2, rejected.Count);
        }

        [Fact]
        public async Task GetBookingById_AfterCreateBooking_ReturnsCorrectInfo()
        {
            await _fixture.ResetDatabaseAsync();

            var evnt = await CreateTestEvent(
                eventRepo: _eventRepo,
                unitOfWork: _unitOfWork,
                title: "Тестовое событие",
                description: "описание...",
                startAt: "2026-12-10T12:00+3:00",
                endAt: "2026-12-10T15:00+3:00",
                totalSeats: 20
            );
            var booking = Booking.Create(evnt.Id);
            await _bookingRepo.CreateAsync(booking);
            await _unitOfWork.SaveChangesAsync();

            // Act
            await using var verifyCtx = _fixture.CreateScopedContext();
            var bookingRepo = verifyCtx.Scope.ServiceProvider.GetRequiredService<IBookingRepository>();
            var found = await bookingRepo.GetByIdAsync(booking.Id);

            // Assert
            Assert.NotNull(found);
            Assert.Null(found.ProcessedAt); // еще не обработано
            Assert.Equal(BookingStatus.Pending, found.Status);
        }

        [Fact]
        public async Task GetBookingById_NotExistingBooking_ReturnsNull()
        {
            // Arrange
            var id = _zeroGuid;

            // Act
            var booking = await _bookingRepo.GetByIdAsync(id);

            // Assert
            Assert.Null(booking);
        }

        [Fact]
        public async Task UpdateBooking_ChangeStatus_ReturnsCorrectStatusAfterUpdate()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();

            var evnt = await CreateTestEvent(
                eventRepo: _eventRepo,
                unitOfWork: _unitOfWork,
                title: "Тестовое событие",
                description: "описание...",
                startAt: "2026-12-10T12:00+3:00",
                endAt: "2026-12-10T15:00+3:00",
                totalSeats: 20
            );
            var booking = Booking.Create(evnt.Id);

            await _bookingRepo.CreateAsync(booking);
            await _unitOfWork.SaveChangesAsync();

            // Act
            var statusBeforeUpdate = booking.Status;
            
            booking.Confirm();
            await _bookingRepo.UpdateAsync(booking);
            await _unitOfWork.SaveChangesAsync();

            // Assert
            await using var verifyCtx = _fixture.CreateScopedContext();
            var bookingRepo = verifyCtx.Scope.ServiceProvider.GetRequiredService<IBookingRepository>();
            var saved = await bookingRepo.GetByIdAsync(booking.Id);

            Assert.NotNull(saved);
            Assert.Equal(BookingStatus.Pending, statusBeforeUpdate);
            Assert.Equal(BookingStatus.Confirmed, saved.Status);
        }

        [Fact]
        public async Task UpdateBooking_NotExistingBooking_ThrowsDbUpdateConcurrencyException()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();

            var evnt = await CreateTestEvent(
                eventRepo: _eventRepo,
                unitOfWork: _unitOfWork,
                title: "Тестовое событие",
                description: "описание...",
                startAt: "2026-12-10T12:00+3:00",
                endAt: "2026-12-10T15:00+3:00",
                totalSeats: 20
            );
            var booking = Booking.Create(evnt.Id);

            // Бронирование создано в памяти, но не в БД. Пытаемся его обновить через репозиторий (его там нет).

            // Act & Assert
            var exception = await Assert.ThrowsAsync<DbUpdateConcurrencyException>(async () =>
            {
                await _bookingRepo.UpdateAsync(booking);
                await _unitOfWork.SaveChangesAsync();
            });
        }

        [Fact]
        public async Task UpdateBooking_IfBookingIsNull_ThrowsArgumentNullException()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();

            var evnt = Event.Create(
                title: "Тестовое событие",
                description: "описание...",
                startAt: ToUtcDateTime("2026-12-10T12:00+3:00"),
                endAt: ToUtcDateTime("2026-12-10T15:00+3:00"),
                totalSeats: 20,
                withValidation: true
            );
            Booking booking = null!;

            // Act & Assert
            var exception = await Assert.ThrowsAsync<ArgumentNullException>(() => _bookingRepo.UpdateAsync(booking));
        }

        [Fact]
        public async Task DeleteBooking_ExistingBooking_Success()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();

            var evnt = await CreateTestEvent(
                eventRepo: _eventRepo,
                unitOfWork: _unitOfWork,
                title: "Тестовое событие",
                description: "описание...",
                startAt: "2026-12-10T12:00+3:00",
                endAt: "2026-12-10T15:00+3:00",
                totalSeats: 20
            );
            var booking = Booking.Create(evnt.Id);

            await _bookingRepo.CreateAsync(booking);
            await _unitOfWork.SaveChangesAsync();

            // Act
            await _bookingRepo.DeleteAsync(booking);
            await _unitOfWork.SaveChangesAsync();

            // Assert
            await using var verifyCtx = _fixture.CreateScopedContext();
            var bookingRepo = verifyCtx.Scope.ServiceProvider.GetRequiredService<IBookingRepository>();
            var deleted = await bookingRepo.GetByIdAsync(booking.Id);

            Assert.Null(deleted);
        }

        [Fact]
        public async Task DeleteBooking_NotExistingBooking_ThrowsDbUpdateConcurrencyException()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();

            var evnt = await CreateTestEvent(
                eventRepo: _eventRepo,
                unitOfWork: _unitOfWork,
                title: "Тестовое событие",
                description: "описание...",
                startAt: "2026-12-10T12:00+3:00",
                endAt: "2026-12-10T15:00+3:00",
                totalSeats: 20
            );
            var booking = Booking.Create(evnt.Id);

            // Бронирование создано в памяти, но не в БД. Пытаемся его удалить через репозиторий (его там нет).

            // Act & Assert
            var exception = await Assert.ThrowsAsync<DbUpdateConcurrencyException>(async () =>
            {
                await _bookingRepo.DeleteAsync(booking);
                await _unitOfWork.SaveChangesAsync();
            });
        }

        [Fact]
        public async Task DeleteBooking_IfBookingIsNull_ThrowsArgumentNullException()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();

            var evnt = Event.Create(
                title: "Тестовое событие",
                description: "описание...",
                startAt: ToUtcDateTime("2026-12-10T12:00+3:00"),
                endAt: ToUtcDateTime("2026-12-10T15:00+3:00"),
                totalSeats: 20,
                withValidation: true
            );
            Booking booking = null!;

            // Act & Assert
            var exception = await Assert.ThrowsAsync<ArgumentNullException>(() => _bookingRepo.DeleteAsync(booking));
        }

        [Fact]
        public async Task DeleteEventWithBookings_CascadeBookingsDelete_Success()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();

            var evnt = await CreateTestEvent(
                eventRepo: _eventRepo,
                unitOfWork: _unitOfWork,
                title: "Тестовое событие",
                description: "описание...",
                startAt: "2026-12-10T12:00+3:00",
                endAt: "2026-12-10T15:00+3:00",
                totalSeats: 20
            );
            var count = 5;
            for (int i = 0; i < count; i++)
                await _bookingRepo.CreateAsync(Booking.Create(evnt.Id));
            await _unitOfWork.SaveChangesAsync();

            var bookingsAfterCreate = await _bookingRepo.GetAllAsync();

            // Act
            // Удаляем событие, связанные с ним бронирования также должны удалиться по условию ON DELETE CASCADE на внешний ключ
            await _eventRepo.DeleteAsync(evnt);
            await _unitOfWork.SaveChangesAsync();

            // Assert
            await using var verifyCtx = _fixture.CreateScopedContext();
            var eventRepo = verifyCtx.Scope.ServiceProvider.GetRequiredService<IBookingRepository>();
            var deleted = await eventRepo.GetByIdAsync(evnt.Id);
            var bookingRepo = verifyCtx.Scope.ServiceProvider.GetRequiredService<IBookingRepository>();
            var bookingsAfterDelete = await bookingRepo.GetAllAsync();

            Assert.Null(deleted);
            Assert.NotEmpty(bookingsAfterCreate);
            Assert.Empty(bookingsAfterDelete);
            Assert.Equal(count, bookingsAfterCreate.Count());
        }
    }
}
