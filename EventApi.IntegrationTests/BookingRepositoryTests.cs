using EventApi.Application.Bookings;
using EventApi.Application.Events;
using EventApi.DataAccess;
using EventApi.Models.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System;
using System.Collections.Generic;
using System.Text;

namespace EventApi.IntegrationTests
{
    public class BookingRepositoryTests : IClassFixture<EventApiFixture>, IDisposable
    {
        private readonly EventApiFixture _fixture;
        private readonly IServiceProvider _serviceProvider;
        private readonly IHostedService _bookingProcessingService;
        private readonly IServiceScope _scope;
        private readonly AppDbContext _dbContext;
        private readonly IEventRepository _eventRepo;
        private readonly IUnitOfWork _unitOfWork;
        private readonly Guid _zeroGuid;
        private readonly Guid _testGuid;
        private readonly Guid _testGuidToDelete;


        public BookingRepositoryTests(EventApiFixture fixture)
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
            _unitOfWork = _scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            _zeroGuid = fixture.zeroGuid;
            _testGuid = fixture.testEventGuid;
            _testGuidToDelete = fixture.testEventGuidToDelete;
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
        public async Task CreateBook_SavesBookToDatabase()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();
            await using var context = _fixture.CreateContext();

            // Act

            // Assert
        }
    }
}
