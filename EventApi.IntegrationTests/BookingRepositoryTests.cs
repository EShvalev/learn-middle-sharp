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
    public class BookingRepositoryTests : IClassFixture<EventApiFixture>, IDisposable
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
            await using var context = _fixture.CreateContext();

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
            await using var context = _fixture.CreateContext();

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
            await using var context = _fixture.CreateContext();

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
        public async Task GetBookingById_AfterCreateBooking_ReturnsCorrectInfo()
        {
            await _fixture.ResetDatabaseAsync();
            await using var context = _fixture.CreateContext();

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
        public async Task UpdateBooking_NotExistingBooking_ThrowsDbUpdateConcurrencyException()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();
            await using var context = _fixture.CreateContext();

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
            await using var context = _fixture.CreateContext();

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
        public async Task DeleteBooking_NotExistingBooking_ThrowsDbUpdateConcurrencyException()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();
            await using var context = _fixture.CreateContext();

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
            await using var context = _fixture.CreateContext();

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
    }
}
