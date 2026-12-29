using EventApi.Application.Bookings;
using EventApi.Application.Common;
using EventApi.Application.Events;
using EventApi.Domain.Bookings;
using EventApi.Domain.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace EventApi.IntegrationTests
{
    [Collection("GlobalCollection")]
    public class BookingRepositoryTests : IAsyncLifetime
    {
        private readonly EventApiFixture _fixture;
        private readonly IServiceProvider _serviceProvider;
        private readonly Guid _zeroGuid;
        
        private IServiceScope _scope = null!;
        private IEventRepository _eventRepo = null!;
        private IBookingRepository _bookingRepo = null!;
        private IUnitOfWork _unitOfWork = null!;

        public BookingRepositoryTests(EventApiFixture fixture)
        {
            _fixture = fixture;
            _serviceProvider = fixture.serviceProvider;

            _zeroGuid = fixture.zeroGuid;
        }

        public async Task InitializeAsync()
        {
            // Сначала сбрасываем БД в PostgreSQL и пересоздаем пользователей с новыми Guid
            await _fixture.ResetDatabaseAsync();

            // И только после этого создаем скоуп и резолвим сервисы — в них попадут актуальные Guid пользователей
            _scope = _serviceProvider.CreateScope();
            _eventRepo = _scope.ServiceProvider.GetRequiredService<IEventRepository>();
            _bookingRepo = _scope.ServiceProvider.GetRequiredService<IBookingRepository>();
            _unitOfWork = _scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        }

        public Task DisposeAsync()
        {
            _scope.Dispose();
            return Task.CompletedTask;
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
                totalSeats: totalSeats
            );

            await eventRepo.CreateAsync(evnt);
            await unitOfWork.SaveChangesAsync();

            return evnt;
        }

        // Вспомогательный метод: создает тестовое бронирование.
        private Booking CreateTestBooking(Guid eventId, Guid? userId = null) => Booking.Create(eventId, userId ?? _fixture.simpleUserGuid);

        [Fact]
        public async Task CreateBooking_ExistingEvent_ReturnsIdAndCorrectStatus()
        {
            // Arrange
            var evnt = Event.Create(
                title: "Тестовое событие",
                description: "описание...",
                startAt: ToUtcDateTime("2026-12-10T12:00+3:00"),
                endAt: ToUtcDateTime("2026-12-10T15:00+3:00"),
                totalSeats: 20
            );
            var booking = CreateTestBooking(evnt.Id);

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
            var evnt = Event.Create(
                title: "Тестовое событие",
                description: "описание...",
                startAt: ToUtcDateTime("2026-12-10T12:00+3:00"),
                endAt: ToUtcDateTime("2026-12-10T15:00+3:00"),
                totalSeats: 20
            );
            var booking = CreateTestBooking(evnt.Id);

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
            var evnt = Event.Create(
                title: "Тестовое событие",
                description: "описание...",
                startAt: ToUtcDateTime("2026-12-10T12:00+3:00"),
                endAt: ToUtcDateTime("2026-12-10T15:00+3:00"),
                totalSeats: 20
            );
            Booking booking = null!;

            // Act & Assert
            var exception = await Assert.ThrowsAsync<ArgumentNullException>(() => _bookingRepo.CreateAsync(booking));
        }

        [Fact]
        public async Task GetAllBookings_AfterCreateBookings_ReturnsCorrectCount()
        {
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
                await _bookingRepo.CreateAsync(CreateTestBooking(evnt.Id));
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
                var booking = CreateTestBooking(evnt.Id);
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
            var evnt = await CreateTestEvent(
                eventRepo: _eventRepo,
                unitOfWork: _unitOfWork,
                title: "Тестовое событие",
                description: "описание...",
                startAt: "2026-12-10T12:00+3:00",
                endAt: "2026-12-10T15:00+3:00",
                totalSeats: 20
            );
            var booking = CreateTestBooking(evnt.Id);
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
            var evnt = await CreateTestEvent(
                eventRepo: _eventRepo,
                unitOfWork: _unitOfWork,
                title: "Тестовое событие",
                description: "описание...",
                startAt: "2026-12-10T12:00+3:00",
                endAt: "2026-12-10T15:00+3:00",
                totalSeats: 20
            );
            var booking = CreateTestBooking(evnt.Id);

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
            var evnt = await CreateTestEvent(
                eventRepo: _eventRepo,
                unitOfWork: _unitOfWork,
                title: "Тестовое событие",
                description: "описание...",
                startAt: "2026-12-10T12:00+3:00",
                endAt: "2026-12-10T15:00+3:00",
                totalSeats: 20
            );
            var booking = CreateTestBooking(evnt.Id);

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
            var evnt = Event.Create(
                title: "Тестовое событие",
                description: "описание...",
                startAt: ToUtcDateTime("2026-12-10T12:00+3:00"),
                endAt: ToUtcDateTime("2026-12-10T15:00+3:00"),
                totalSeats: 20
            );
            Booking booking = null!;

            // Act & Assert
            var exception = await Assert.ThrowsAsync<ArgumentNullException>(() => _bookingRepo.UpdateAsync(booking));
        }

        [Fact]
        public async Task DeleteBooking_ExistingBooking_Success()
        {
            // Arrange
            var evnt = await CreateTestEvent(
                eventRepo: _eventRepo,
                unitOfWork: _unitOfWork,
                title: "Тестовое событие",
                description: "описание...",
                startAt: "2026-12-10T12:00+3:00",
                endAt: "2026-12-10T15:00+3:00",
                totalSeats: 20
            );
            var booking = CreateTestBooking(evnt.Id);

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
            var evnt = await CreateTestEvent(
                eventRepo: _eventRepo,
                unitOfWork: _unitOfWork,
                title: "Тестовое событие",
                description: "описание...",
                startAt: "2026-12-10T12:00+3:00",
                endAt: "2026-12-10T15:00+3:00",
                totalSeats: 20
            );
            var booking = CreateTestBooking(evnt.Id);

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
            var evnt = Event.Create(
                title: "Тестовое событие",
                description: "описание...",
                startAt: ToUtcDateTime("2026-12-10T12:00+3:00"),
                endAt: ToUtcDateTime("2026-12-10T15:00+3:00"),
                totalSeats: 20
            );
            Booking booking = null!;

            // Act & Assert
            var exception = await Assert.ThrowsAsync<ArgumentNullException>(() => _bookingRepo.DeleteAsync(booking));
        }

        [Fact]
        public async Task DeleteEventWithBookings_CascadeBookingsDelete_Success()
        {
            // Arrange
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
                await _bookingRepo.CreateAsync(CreateTestBooking(evnt.Id));
            await _unitOfWork.SaveChangesAsync();

            var bookingsAfterCreate = await _bookingRepo.GetAllAsync();

            // Act
            // Удаляем событие, связанные с ним бронирования также должны удалиться по условию ON DELETE CASCADE на внешний ключ
            await _eventRepo.DeleteAsync(evnt);
            await _unitOfWork.SaveChangesAsync();

            // Assert
            await using var verifyCtx = _fixture.CreateScopedContext();
            var eventRepo = verifyCtx.Scope.ServiceProvider.GetRequiredService<IEventRepository>();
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