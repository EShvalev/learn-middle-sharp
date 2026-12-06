using Docker.DotNet.Models;
using EventApi.Application.Bookings;
using EventApi.Application.Events;
using EventApi.Application.Exceptions;
using EventApi.DataAccess;
using EventApi.Models.Bookings;
using EventApi.Models.Events;
//using EventApi.Tests;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.Collections.Concurrent;

namespace EventApi.IntegrationTests
{
    public class BookingConcurrencyTests : IClassFixture<EventApiFixture>, IDisposable
    {
        private readonly EventApiFixture _fixture;
        private readonly IServiceProvider _serviceProvider;
        private readonly IBookingService _bookingService;
        private readonly IEventService _eventService;
        private readonly IEventRepository _eventRepo;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IHostedService _bookingProcessingService;
        private readonly IServiceScope _scope;
        private readonly AppDbContext _dbContext;
        private readonly Guid _zeroGuid;
        private readonly Guid _testGuid;
        private readonly Guid _testGuidToDelete;

        public BookingConcurrencyTests(EventApiFixture fixture)
        {
            _fixture = fixture;
            _serviceProvider = fixture.serviceProvider;

            _bookingProcessingService = _serviceProvider
                .GetServices<IHostedService>()
                .OfType<BookingProcessingService>()
                .First();

            _scope = _serviceProvider.CreateScope();
            _dbContext = _scope.ServiceProvider.GetRequiredService<AppDbContext>();
            _eventRepo = _scope.ServiceProvider.GetRequiredService<IEventRepository>();
            _eventService = _scope.ServiceProvider.GetRequiredService<IEventService>();
            _bookingService = _scope.ServiceProvider.GetRequiredService<IBookingService>();
            _unitOfWork = _scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            _zeroGuid = fixture.zeroGuid;
            _testGuid = fixture.testEventGuid;
            _testGuidToDelete = fixture.testEventGuidToDelete;
        }

        public void Dispose()
        {
            _scope.Dispose();
        }

        // Вспомогательный метод для тестов: создает тестовое событие.
        private async Task<Event> CreateTestEvent(IEventRepository eventRepo, IUnitOfWork unitOfWork, int totalSeats)
        {
            var evnt = Event.Create(
                title: "Джазовые портреты вокалистов",
                description: "Звезды мирового джаза",
                startAt: DateTimeOffset.Parse("2026-10-09T19:00:00+03").UtcDateTime,
                endAt: DateTimeOffset.Parse("2026-10-09T21:00:00+03").UtcDateTime,
                totalSeats: totalSeats,
                withValidation: true
            );

            await eventRepo.CreateAsync(evnt);
            await unitOfWork.SaveChangesAsync();

            return evnt;
        }

        [Fact]
        public async Task CreateBooking_AfterProcessingByBPS_ReturnsCorrectState()
        {
            // Arrange
            //await _fixture.ResetDatabaseAsync();
            var evnt = await _eventService.GetEventByIdAsync(_testGuid);
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20)); // предельное время цикла, чтобы не зависал бескоонечно если что не так
            using var taskBPS = _bookingProcessingService.StartAsync(cts.Token);

            // Act
            BookingDto booking_before_processing = await _bookingService.CreateBookingAsync(evnt.Id);
            BookingDto booking_after_processing = booking_before_processing;

            try
            {
                while (!cts.Token.IsCancellationRequested)
                {
                    await Task.Delay(500); // уменьшил цикл опроса с 700 до 500 мс

                    await using var scope = _serviceProvider.CreateAsyncScope();
                    var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();
                    booking_after_processing = await bookingService.GetBookingByIdAsync(booking_before_processing.Id);

                    // Если статус брони изменился (не начальный), выходим из цикла через cts.Cancel (он же остановливает фоновый BPS)
                    if (booking_after_processing.Status != BookingStatus.Pending)
                        cts.Cancel();
                }
            }
            finally
            {
                await _bookingProcessingService.StopAsync(cts.Token);
            }

            // Assert
            Assert.Equal(BookingStatus.Pending, booking_before_processing.Status);
            Assert.Equal(BookingStatus.Confirmed, booking_after_processing.Status);
        }

        [Fact]
        public async Task CreateConcurrentBookings_ExistingEvent_ReturnsCorrectSuccessCountAndExceptionCount()
        {
            // Arrange
            //await _fixture.ResetDatabaseAsync();
            await using var context = _fixture.CreateContext();
            var eventRepo = _scope.ServiceProvider.GetRequiredService<IEventRepository>();
            var unitOfWork = _scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var evnt = await CreateTestEvent(eventRepo, unitOfWork, totalSeats: 5);
            int expectedSeats = 0;

            int count = 20; // 5 должно создаться успешно + 15 NoAvailableSeatsException
            var allTasks = Enumerable.Range(0, count)
                .Select(_ => Task.Run(async () =>
                {
                    await using var scope = _serviceProvider.CreateAsyncScope();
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
            await context.Entry(evnt).ReloadAsync();

            // Assert
            Assert.Equal(5, allTasks.Where(t => t.IsCompletedSuccessfully).Count());
            Assert.Equal(15, allTasks.Where(t => t.IsFaulted && typeof(NoAvailableSeatsException) == t.Exception?.InnerException?.GetType()).Count());
            Assert.Equal(expectedSeats, evnt.AvailableSeats);
        }

        [Fact]
        public async Task CreateConcurrentBookings_ExistingEvent_ReturnsCorrectUniqueIdsCount()
        {
            // Arrange
            //await _fixture.ResetDatabaseAsync();
            await using var context = _fixture.CreateContext();
            var eventRepo = _scope.ServiceProvider.GetRequiredService<IEventRepository>();
            var unitOfWork = _scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            int count = 10; // должны создаться успешно с уникальными Id
            var evnt = await CreateTestEvent(eventRepo, unitOfWork, totalSeats: count);
            int expectedSeats = 0;

            // Act
            var ids = new ConcurrentBag<Guid>();
            var allTasks = Enumerable.Range(0, count)
                .Select(_ => Task.Run(async () =>
                {
                    await using var scope = _serviceProvider.CreateAsyncScope();
                    var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();
                    var booking = bookingService.CreateBookingAsync(evnt.Id);
                    ids.Add(booking.Result.Id);
                }
                ));

            await Task.WhenAll(allTasks);
            // После манипуляций с бронированием событие нужно перезапрашивать из хранилища, т.к. в Task.Run создавались локальные БД контексты.
            await context.Entry(evnt).ReloadAsync();

            // Assert
            Assert.Equal(count, ids.Distinct().Count());
            Assert.Equal(expectedSeats, evnt.AvailableSeats);
        }

    }
}
