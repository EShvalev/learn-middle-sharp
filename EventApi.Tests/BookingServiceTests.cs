using EventApi.Application.Bookings;
using EventApi.Application.Events;
using EventApi.Domain.Bookings;
using EventApi.Domain.Events;
using EventApi.Domain.Exceptions;
using EventApi.Infrastructure.Persistence;
using EventApi.IntegrationTests;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.Collections.Concurrent;

namespace EventApi.Tests
{
    //[Collection("GlobalCollection")]
    public class BookingServiceTests : IClassFixture<EventApiFixture>, IAsyncLifetime
    {
        private readonly EventApiFixture _fixture;
        private readonly IServiceProvider _serviceProvider;
        private readonly IHostedService _bookingProcessingService;
        private readonly Guid _zeroGuid;

        private IBookingService _bookingService = null!;
        private IEventService _eventService = null!;
        private IServiceScope _scope = null!;
        private AppDbContext _dbContext = null!;
        private Guid _testGuid;
        private Guid _testGuidToDelete;
        private Guid _adminUserGuid;
        private Guid _simpleUserGuid;

        public BookingServiceTests(EventApiFixture fixture)
        {
            _fixture = fixture;
            _serviceProvider = fixture.serviceProvider;

            _bookingProcessingService = _serviceProvider//.GetRequiredService<BookingProcessingService>();
                .GetServices<IHostedService>()
                .OfType<BookingProcessingService>()
                .First();

            _zeroGuid = fixture.zeroGuid;
        }

        public async Task InitializeAsync()
        {
            // Сначала сбрасываем БД в PostgreSQL и пересоздаем пользователей с новыми Guid
            await _fixture.ResetAndSeedAsync();

            // Нужно заново получить Guid для тестовых событий и пользователей, т.к. они были пересозданы при вызове ResetAndSeedAsync выше
            _testGuid = _fixture.testEventGuid;
            _testGuidToDelete = _fixture.testEventGuidToDelete;
            _adminUserGuid = _fixture.adminUserGuid;
            _simpleUserGuid = _fixture.simpleUserGuid;

            // И только после этого создаем скоуп и резолвим сервисы — в них попадут актуальные Guid пользователей
            _scope = _serviceProvider.CreateScope();
            _dbContext = _scope.ServiceProvider.GetRequiredService<AppDbContext>();
            _eventService = _scope.ServiceProvider.GetRequiredService<IEventService>();
            _bookingService = _scope.ServiceProvider.GetRequiredService<IBookingService>();
        }

        public Task DisposeAsync()
        {
            _scope.Dispose();
            return Task.CompletedTask;
        }

        // Вспомогательный метод для тестов: создает тестовое событие.
        private async Task<Event> CreateTestEvent(string title, DateTime startAt, int totalSeats)
        {
            var evnt = Event.Create(
                title: title,
                description: null,
                startAt: new DateTimeOffset(startAt, TimeZoneInfo.Local.GetUtcOffset(startAt)).UtcDateTime,
                endAt: new DateTimeOffset(startAt.AddHours(2), TimeZoneInfo.Local.GetUtcOffset(startAt)).UtcDateTime,
                totalSeats: totalSeats
            );

            await _dbContext.Events.AddAsync(evnt);
            await _dbContext.SaveChangesAsync();

            return evnt;
        }

        // Вспомогательный метод: создает тестовое бронирование.
        private Booking CreateTestBooking(Guid eventId, Guid? userId = null) => Booking.Create(eventId, userId ?? _fixture.simpleUserGuid);

        [Fact]
        public async Task CreateBooking_ExistingEvent_ReturnsId()
        {
            // Arrange
            var evnt = await _eventService.GetEventByIdAsync(_testGuid);

            // Act
            var booking = await _bookingService.CreateBookingAsync(evnt.Id);

            // Assert
            Assert.True(booking.Id != _zeroGuid);
        }

        [Fact]
        public async Task CreateBooking_JustAfterCreating_ReturnsCorrectState()
        {
            // Arrange
            var evnt = await _eventService.GetEventByIdAsync(_testGuid);

            // Act
            var booking = await _bookingService.CreateBookingAsync(evnt.Id);

            // Assert
            Assert.Equal(BookingStatus.Pending, booking.Status);
        }

        [Fact]
        public async Task CreateBooking_AfterProcessingByBPS_ReturnsCorrectState()
        {
            // Arrange
            var evnt = await _eventService.GetEventByIdAsync(_testGuid);
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20)); // предельное время цикла, чтобы не зависал бескоонечно если что не так
            using var taskBPS = _bookingProcessingService.StartAsync(cts.Token);

            // Act
            BookingDto booking_before_processing = await _bookingService.CreateBookingAsync(evnt.Id);
            BookingDto booking_after_processing = booking_before_processing;

            while (!cts.Token.IsCancellationRequested)
            {
                await Task.Delay(7000); // на каждой итерации ждем 7 сек = 5+2 (тик BPS таймера + задержка обработки)

                using var scope = _serviceProvider.CreateScope();
                var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();
                booking_after_processing = await bookingService.GetBookingByIdAsync(booking_before_processing.Id);

                // Если статус брони изменился (не начальный), выходим из цикла через cts.Cancel (он же остановливает фоновый BPS)
                if (booking_after_processing.Status != BookingStatus.Pending)
                    cts.Cancel();
            }
            ;

            // Assert
            Assert.Equal(BookingStatus.Pending, booking_before_processing.Status);
            Assert.Equal(BookingStatus.Confirmed, booking_after_processing.Status);
        }

        [Fact]
        public async Task CreateSeveralBookings_ExistingEvent_ReturnsUniqueIds()
        {
            // Arrange
            var evnt = await _eventService.GetEventByIdAsync(_testGuid);
            int count = 5;
            HashSet<Guid> ids = new HashSet<Guid>();

            // Act
            for (int i = 0; i < count; i++)
            {
                var booking = await _bookingService.CreateBookingAsync(evnt.Id);
                ids.Add(booking.Id);
            }

            // Assert
            Assert.DoesNotContain(_zeroGuid, ids);
            Assert.Equal(count, ids.Count());
        }

        [Fact]
        public async Task GetBookingById_AfterCreating_ReturnsCorrectInfo()
        {
            // Arrange
            var evnt = await _eventService.GetEventByIdAsync(_testGuid);
            var expected = await _bookingService.CreateBookingAsync(evnt.Id);

            // Act
            var booking = await _bookingService.GetBookingByIdAsync(expected.Id);

            // Assert
            Assert.Equal(expected.Id, booking.Id);

            // Сразу после создания статус должен быть Pending, поле ProcessedAt не заполнено
            Assert.Null(booking.ProcessedAt);
            Assert.Equal(BookingStatus.Pending, booking.Status);
        }

        [Fact]
        public async Task GetBookingById_NotExistingId_ThrowsBookingNotFoundException()
        {
            // Arrange
            var id = _zeroGuid;

            // Act & Assert
            var exception = await Assert.ThrowsAsync<NotFoundException>(() => _bookingService.GetBookingByIdAsync(id));

            // Assert
            Assert.Equal(typeof(NotFoundException), exception.GetType());
        }

        [Fact]
        public async Task CreateBooking_NotExistingEvent_ThrowsEventNotFoundException()
        {
            // Arrange
            var eventId = _zeroGuid;

            // Act & Assert
            var exception = await Assert.ThrowsAsync<NotFoundException>(() => _bookingService.CreateBookingAsync(eventId));

            // Assert
            Assert.Equal(typeof(NotFoundException), exception.GetType());
        }

        [Fact]
        public async Task CreateBooking_AfterDeletingEvent_ThrowsEventNotFoundException()
        {
            // Arrange
            var eventId = _testGuidToDelete;

            // Act & Assert
            var exception = await Assert.ThrowsAsync<NotFoundException>(async () =>
            {
                await _eventService.DeleteAsync(eventId);
                await _bookingService.CreateBookingAsync(eventId);
            });

            // Assert
            Assert.Equal(typeof(NotFoundException), exception.GetType());
        }

        [Fact]
        public async Task CreateBooking_PastDateEvent_ThrowsBookingPastEventException()
        {
            // Arrange
            var pastDate = DateTime.Now.AddDays(-2);
            var evnt = await CreateTestEvent(title: "Событие в прошлом", startAt: pastDate, totalSeats: 1);

            // Act & Assert
            var exception = await Assert.ThrowsAsync<BookingPastEventException>(() => _bookingService.CreateBookingAsync(evnt.Id));

            // Assert
            Assert.Equal(typeof(BookingPastEventException), exception.GetType());
        }

        [Fact]
        public async Task CreateBooking_FutureDateEvent_ReturnsCorrectState()
        {
            // Arrange
            var futureDate = DateTime.Now.AddDays(2);
            var evnt = await CreateTestEvent(title: "Событие в будущем", startAt: futureDate, totalSeats: 1);

            // Act
            var booking = await _bookingService.CreateBookingAsync(evnt.Id);

            // Assert
            Assert.Equal(BookingStatus.Pending, booking.Status);
        }

        [Fact]
        public async Task CreateBooking_ExceedsLimit_ThrowsBookingLimitException()
        {
            // Arrange
            var futureDate = DateTime.Now.AddDays(2);
            var evnt = await CreateTestEvent(title: "Событие в будущем", startAt: futureDate, totalSeats: 30);
            var limit = Booking.MaxActiveBookingsPerUser;
            var creatingTryCount = limit + 1;

            // Act & Assert
            var exception = await Assert.ThrowsAsync<BookingLimitException>(async () =>
            {
                for (int i = 0; i < creatingTryCount; i++)
                    await _bookingService.CreateBookingAsync(evnt.Id);
            });

            // Assert
            Assert.Equal(typeof(BookingLimitException), exception.GetType());
        }

        [Fact]
        public async Task CreateBooking_NoExceedsLimitWhenDifferentUsers_ReturnsCorrectCount()
        {
            // Arrange
            var futureDate = DateTime.Now.AddDays(2);
            var evnt = await CreateTestEvent(title: "Событие в будущем", startAt: futureDate, totalSeats: 30);
            var limit = Booking.MaxActiveBookingsPerUser;
            var creatingTryCount = 2 * limit;
            var expectedAvailSeats = evnt.TotalSeats - creatingTryCount;

            var currentUser = _scope.ServiceProvider.GetRequiredService<TestCurrentUser>();

            // Act & Assert
            var ids = new ConcurrentBag<Guid>();
            for (int i = 0; i < creatingTryCount; i++)
            {
                if (i % 2 == 0)
                    currentUser.SetUser(_adminUserGuid, isAdmin: true);
                else
                    currentUser.SetUser(_simpleUserGuid, isAdmin: false);
                var booking = await _bookingService.CreateBookingAsync(evnt.Id);
                ids.Add(booking.Id);
            }

            // Обновим реальное состояние события из БД
            await _dbContext.Entry(evnt).ReloadAsync();

            // Assert
            Assert.Equal(creatingTryCount, ids.Distinct().Count());
            Assert.Equal(expectedAvailSeats, evnt.AvailableSeats);
        }

        [Fact]
        public async Task CancelBooking_AdminUserCanCancelAnyBookings_Success()
        {
            // Arrange
            var futureDate = DateTime.Now.AddDays(2);
            var evnt = await CreateTestEvent(title: "Событие в будущем", startAt: futureDate, totalSeats: 5);

            // Обычный user создает бронь
            var currentUser = _scope.ServiceProvider.GetRequiredService<TestCurrentUser>();
            currentUser.SetUser(_simpleUserGuid, isAdmin: false);
            var booking = await _bookingService.CreateBookingAsync(evnt.Id);

            // Переключаем контект на админа, он создает свою бронь
            currentUser.SetUser(_simpleUserGuid, isAdmin: false);
            var ownBooking = await _bookingService.CreateBookingAsync(evnt.Id);

            // Act
            // Не меняем контекст, текущий пользователь Админ
            await _bookingService.CancelBookingAsync(ownBooking.Id); // отменяет свою бронь
            await _bookingService.CancelBookingAsync(booking.Id); // отменяет чужую бронь

            // Assert
            Assert.Equal(evnt.AvailableSeats, evnt.TotalSeats); // сколько было свободных мест при создании события, столько и осталось после отмены броней
        }

        [Fact]
        public async Task CancelBooking_SimpleUserCanCancelOwnBookings_Success()
        {
            // Arrange
            var futureDate = DateTime.Now.AddDays(2);
            var evnt = await CreateTestEvent(title: "Событие в будущем", startAt: futureDate, totalSeats: 5);

            // Обычный user создает бронь
            var currentUser = _scope.ServiceProvider.GetRequiredService<TestCurrentUser>();
            currentUser.SetUser(_simpleUserGuid, isAdmin: false);
            var booking = await _bookingService.CreateBookingAsync(evnt.Id);

            // Act
            await _bookingService.CancelBookingAsync(booking.Id); // отменяет свою бронь

            // Assert
            Assert.Equal(evnt.AvailableSeats, evnt.TotalSeats); // сколько было свободных мест при создании события, столько и осталось после отмены брони
        }

        [Fact]
        public async Task CancelBooking_SimpleUserCannotCancelOthersBooking_ThrowsPermissionDeniedException()
        {
            // Arrange
            var futureDate = DateTime.Now.AddDays(2);
            var evnt = await CreateTestEvent(title: "Событие в будущем", startAt: futureDate, totalSeats: 5);

            // Админ создает бронь
            var currentUser = _scope.ServiceProvider.GetRequiredService<TestCurrentUser>();
            currentUser.SetUser(_adminUserGuid, isAdmin: true);
            var booking = await _bookingService.CreateBookingAsync(evnt.Id);

            // Act & Assert
            var exception = await Assert.ThrowsAsync<PermissionDeniedException>(async () =>
            {
                // Переключаем контекст на обычного пользвателя
                currentUser.SetUser(_simpleUserGuid, isAdmin: false);
                // Пытается отменить чужую бронь, должно вылетель исключение 
                await _bookingService.CancelBookingAsync(booking.Id);
            });

            // Assert
            Assert.Equal(typeof(PermissionDeniedException), exception.GetType());
        }

        [Fact]
        public async Task BookingStore_AddBooking_GetBooking()
        {
            // Arrange
            var eventId = _testGuid;
            var expected = CreateTestBooking(_testGuid);

            // Act
            await _dbContext.Bookings.AddAsync(expected);
            await _dbContext.SaveChangesAsync();
            var booking = await _dbContext.Bookings.FirstOrDefaultAsync(b => b.Id == expected.Id);

            // Assert
            Assert.Equal(expected.Id, booking?.Id);
        }

        [Fact]
        public async Task Booking_CreateNew_GetStatus()
        {
            // Arrange
            var eventId = _testGuid;

            // Act
            var booking = CreateTestBooking(_testGuid);

            // Assert
            Assert.Equal(BookingStatus.Pending, booking.Status);
            Assert.Null(booking.ProcessedAt);
        }

        [Fact]
        public async Task Booking_Confirm_GetStatus()
        {
            // Arrange
            var eventId = _testGuid;

            // Act
            var booking = CreateTestBooking(_testGuid);
            booking.Confirm();

            // Assert
            Assert.Equal(BookingStatus.Confirmed, booking.Status);
            Assert.NotNull(booking.ProcessedAt);
        }
    }
}
