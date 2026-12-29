using EventApi.Application.Bookings;
using EventApi.Infrastructure.Persistence;
using EventApi.Domain.Bookings;
using EventApi.Domain.Events;
using EventApi.Domain.Exceptions;
using Microsoft.Extensions.DependencyInjection;
using System.Collections.Concurrent;

namespace EventApi.Tests
{
    //[Collection("GlobalCollection")]
    public class BookingServiceSeatProcTests : IClassFixture<EventApiFixture>, IAsyncLifetime
    {
        private readonly EventApiFixture _fixture;
        private readonly IServiceProvider _serviceProvider;
        private readonly Guid _zeroGuid;
        private IServiceScope _scope = null!;
        private AppDbContext _dbContext = null!;
        private IBookingService _bookingService = null!;

        public BookingServiceSeatProcTests(EventApiFixture fixture)
        {
            _fixture = fixture;
            _serviceProvider = fixture.serviceProvider;

            _zeroGuid = fixture.zeroGuid;
        }

        public async Task InitializeAsync()
        {
            // Сначала сбрасываем БД в PostgreSQL и пересоздаем пользователей с новыми Guid
            await _fixture.ResetAndSeedAsync();

            // И только после этого создаем скоуп и резолвим сервисы — в них попадут актуальные Guid пользователей
            _scope = _serviceProvider.CreateScope();
            _dbContext = _scope.ServiceProvider.GetRequiredService<AppDbContext>();
            _bookingService = _scope.ServiceProvider.GetRequiredService<IBookingService>();
        }

        public Task DisposeAsync()
        {
            _scope.Dispose();
            return Task.CompletedTask;
        }

        // Вспомогательный метод для тестов: создает тестовое событие.
        private async Task<Event> CreateTestEvent(int totalSeats)
        {
            var evnt = Event.Create(
                title: "Джазовые портреты вокалистов",
                description: "Звезды мирового джаза",
                startAt: DateTimeOffset.Parse("2027-10-09T19:00:00+03").UtcDateTime,
                endAt: DateTimeOffset.Parse("2027-10-09T21:00:00+03").UtcDateTime,
                totalSeats: totalSeats
            );

            await _dbContext.Events.AddAsync(evnt);
            await _dbContext.SaveChangesAsync();

            return evnt;
        }

        [Fact]
        public async Task CreateBooking_JustAfterCreating_ReturnsCorrectStateAndSeats()
        {
            // Arrange
            var evnt = await CreateTestEvent(totalSeats: 1);
            int expectedSeats = evnt.AvailableSeats - 1;

            // Act
            var booking = await _bookingService.CreateBookingAsync(evnt.Id);
            // После манипуляций с бронированием событие нужно запрашивать из хранилища, т.к. именно в нем содержится актуальная версия состояния
            await _dbContext.Entry(evnt).ReloadAsync();
            //evnt = await _dbContext.Events.FindAsync(evnt.Id);

            // Assert
            Assert.Equal(BookingStatus.Pending, booking.Status);
            Assert.Equal(expectedSeats, evnt.AvailableSeats);
        }

        [Fact]
        public async Task CreateSeveralBookings_ExistingEvent_ReturnsUniqueIdsAndZeroAvailableSeats()
        {
            // Arrange
            var evnt = await CreateTestEvent(totalSeats: 5);
            int count = evnt.AvailableSeats;
            HashSet<Guid> ids = new HashSet<Guid>();
            int expectedSeats = 0;

            // Act
            for (int i = 0; i < count; i++)
            {
                var booking = await _bookingService.CreateBookingAsync(evnt.Id);
                ids.Add(booking.Id);
            }
            // После манипуляций с бронированием событие нужно запрашивать из хранилища, т.к. именно в нем содержится актуальная версия состояния
            await _dbContext.Entry(evnt).ReloadAsync();
            //evnt = await _dbContext.Events.FindAsync(evnt.Id);

            // Assert
            Assert.DoesNotContain(_zeroGuid, ids);
            Assert.Equal(count, ids.Count());
            Assert.Equal(expectedSeats, evnt.AvailableSeats);
        }

        [Fact]
        public async Task CreateSeveralBookings_ExistingEvent_ThrowsNoAvailableSeatsExceptionWhenOverbook()
        {
            // Arrange
            var evnt = await CreateTestEvent(totalSeats: 2);
            int count = evnt.AvailableSeats + 1; // Overbook!!!

            // Act
            var exception = await Assert.ThrowsAsync<NoAvailableSeatsException>(async () =>
            {
                for (int i = 0; i < count; i++)
                {
                    await _bookingService.CreateBookingAsync(evnt.Id);
                }
            });

            // Assert
            Assert.Equal(typeof(NoAvailableSeatsException), exception.GetType());
        }

        [Fact]
        public async Task CreateBooking_ExistingEvent_ThrowsNoAvailableSeatsExceptionWhenNoAvailSeats()
        {
            // Arrange
            var evnt = await CreateTestEvent(totalSeats: 1);

            // Act
            await _bookingService.CreateBookingAsync(evnt.Id); // резевируем одно место, т.к. всего было одно, следующий вызов должен выбросить исключение

            var exception = await Assert.ThrowsAsync<NoAvailableSeatsException>(async () => await _bookingService.CreateBookingAsync(evnt.Id));

            // Assert
            Assert.Equal(typeof(NoAvailableSeatsException), exception.GetType());
        }

        [Fact]
        public async Task CreateBooking_AfterConfirming_ReturnsCorrectStatusAndSeats()
        {
            // Arrange
            var evnt = await CreateTestEvent(totalSeats: 1);
            var expected = await _bookingService.CreateBookingAsync(evnt.Id);
            int expectedSeats = evnt.AvailableSeats; // после отмены брони количество свободных мест не должно измениться

            // Act
            var booking = await _bookingService.ConfirmBookingAsync(expected.Id);

            // Assert
            Assert.Equal(expected.Id, booking.Id);
            // После подтверждения статус должен быть Confirmed, поле ProcessedAt заполнено
            Assert.Equal(BookingStatus.Confirmed, booking.Status);
            Assert.NotNull(booking.ProcessedAt);
            // AvailableSeats после подтверждения брони не меняется
            Assert.Equal(expectedSeats, evnt.AvailableSeats);
        }

        [Fact]
        public async Task CreateBooking_AfterRejecting_ReturnsCorrectStatusAndSeats()
        {
            // Arrange
            var evnt = await CreateTestEvent(totalSeats: 1);
            var expected = await _bookingService.CreateBookingAsync(evnt.Id);
            // После манипуляций с бронированием событие нужно запрашивать из хранилища, т.к. именно в нем содержится актуальная версия состояния
            await _dbContext.Entry(evnt).ReloadAsync();
            //evnt = await _dbContext.Events.FindAsync(evnt.Id);
            int expectedSeats = evnt.AvailableSeats + 1; // после отмены брони одно свободное место должно вернуться

            // Act
            var booking = await _bookingService.RejectBookingAsync(expected.Id);
            // После манипуляций с бронированием событие нужно запрашивать из хранилища, т.к. именно в нем содержится актуальная версия состояния
            await _dbContext.Entry(evnt).ReloadAsync();
            //evnt = await _dbContext.Events.FindAsync(evnt.Id);

            // Assert
            Assert.Equal(expected.Id, booking.Id);
            // После отмены статус должен быть Rejected, поле ProcessedAt заполнено
            Assert.Equal(BookingStatus.Rejected, booking.Status);
            Assert.NotNull(booking.ProcessedAt);
            // AvailableSeats после отмены брони
            Assert.Equal(expectedSeats, evnt.AvailableSeats);
        }

        [Fact]
        public async Task CreateBooking_AfterRejecting_CanCreateAnotherBooking()
        {
            // Arrange
            var evnt = await CreateTestEvent(totalSeats: 1);
            var first_booking = await _bookingService.CreateBookingAsync(evnt.Id);

            // Act
            await _bookingService.RejectBookingAsync(first_booking.Id);
            var another_booking = await _bookingService.CreateBookingAsync(evnt.Id);

            // Assert
            // Вторая бронь создана в начальном статусе
            Assert.Equal(BookingStatus.Pending, another_booking.Status);
            Assert.Null(another_booking.ProcessedAt);
        }

        [Fact]
        public async Task CreateConcurrentBookings_ExistingEvent_ReturnsCorrectSuccessCountAndExceptionCount()
        {
            // Arrange
            var evnt = await CreateTestEvent(totalSeats: 5);
            int expectedSeats = 0;

            int count = 20; // 5 должно создаться успешно + 15 NoAvailableSeatsException
            var allTasks = Enumerable.Range(0, count)
                .Select(_ => Task.Run(async () =>
                {
                    using var scope = _serviceProvider.CreateScope();
                    var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();
                    await bookingService.CreateBookingAsync(evnt.Id);
                }))
                .ToList();

            // Act
            var exception = await Assert.ThrowsAsync<NoAvailableSeatsException>(async () =>
            {
                await Task.WhenAll(allTasks);
            });
            // После манипуляций с бронированием событие нужно перезапрашивать из хранилища, т.к. в Task.Run создавались локальные БД контексты.
            await _dbContext.Entry(evnt).ReloadAsync();

            // Assert
            Assert.Equal(5, allTasks.Where(t => t.IsCompletedSuccessfully).Count());
            Assert.Equal(15, allTasks.Where(t => t.IsFaulted && typeof(NoAvailableSeatsException) == t.Exception?.InnerException?.GetType()).Count());
            Assert.Equal(expectedSeats, evnt.AvailableSeats);
        }

        [Fact]
        public async Task CreateConcurrentBookings_ExistingEvent_ReturnsCorrectUniqueIdsCount()
        {
            // Arrange
            int count = 10; // должны создаться успешно с уникальными Id
            var evnt = await CreateTestEvent(totalSeats: count);
            int expectedSeats = 0;

            // Act
            var ids = new ConcurrentBag<Guid>();
            var allTasks = Enumerable.Range(0, count)
                .Select(_ => Task.Run(async () =>
                {
                    using var scope = _serviceProvider.CreateScope();
                    var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();
                    var booking = await bookingService.CreateBookingAsync(evnt.Id);
                    ids.Add(booking.Id);
                }
                ));

            await Task.WhenAll(allTasks);
            // После манипуляций с бронированием событие нужно перезапрашивать из хранилища, т.к. в Task.Run создавались локальные БД контексты.
            await _dbContext.Entry(evnt).ReloadAsync();

            // Assert
            Assert.Equal(count, ids.Distinct().Count());
            Assert.Equal(expectedSeats, evnt.AvailableSeats);
        }
    }
}