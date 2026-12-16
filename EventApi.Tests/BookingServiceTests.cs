using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using EventApi.Application.Bookings;
using EventApi.Application.Events;
using EventApi.Application.Exceptions;
using EventApi.Domain.Bookings;
using EventApi.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EventApi.Tests
{
    //[Collection("GlobalCollection")]
    public class BookingServiceTests : IClassFixture<EventApiFixture>, IDisposable
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly IBookingService _bookingService;
        private readonly IEventService _eventService;
        private readonly IHostedService _bookingProcessingService;
        private readonly IServiceScope _scope;
        private readonly AppDbContext _dbContext;
        private readonly Guid _zeroGuid;
        private readonly Guid _testGuid;
        private readonly Guid _testGuidToDelete;

        public BookingServiceTests(EventApiFixture fixture)
        {
            _serviceProvider = fixture.serviceProvider;

            _bookingProcessingService = _serviceProvider//.GetRequiredService<BookingProcessingService>();
                .GetServices<IHostedService>()
                .OfType<BookingProcessingService>()
                .First();

            _scope = _serviceProvider.CreateScope();
            _dbContext = _scope.ServiceProvider.GetRequiredService<AppDbContext>();
            _eventService = _scope.ServiceProvider.GetRequiredService<IEventService>();
            _bookingService = _scope.ServiceProvider.GetRequiredService<IBookingService>();

            _zeroGuid = fixture.zeroGuid;
            _testGuid = fixture.testEventGuid;
            _testGuidToDelete = fixture.testEventGuidToDelete;
        }

        public void Dispose()
        {
            _scope.Dispose();
        }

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
        public async Task BookingStore_AddBooking_GetBooking()
        {
            // Arrange
            var eventId = _testGuid;
            var expected = Booking.Create(_testGuid);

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
            var booking = Booking.Create(_testGuid);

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
            var booking = Booking.Create(_testGuid);
            booking.Confirm();

            // Assert
            Assert.Equal(BookingStatus.Confirmed, booking.Status);
            Assert.NotNull(booking.ProcessedAt);
        }
    }
}
