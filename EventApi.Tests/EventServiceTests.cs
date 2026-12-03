using Microsoft.Extensions.DependencyInjection;
using EventApi.Application.Events;
using EventApi.Application.Exceptions;
using EventApi.Models.Exceptions;

namespace EventApi.Tests
{
    public class EventServiceTests : IClassFixture<EventApiFixture>
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly IEventService _eventService;
        private readonly Guid _zeroGuid;
        private readonly Guid _testGuid;
        private readonly Guid _testGuidToDelete;
        private readonly int _VeryLongPageSize = 1000000;

        public EventServiceTests(EventApiFixture fixture)
        {
            _serviceProvider = fixture.serviceProvider;
            _eventService = _serviceProvider.GetRequiredService<IEventService>();
            _zeroGuid = fixture.zeroGuid;
            _testGuid = fixture.testEventGuid;
            _testGuidToDelete = fixture.testEventGuidToDelete;
        }

        [Fact]
        public async Task GetEvents_AllOnSinglePage_ReturnsExpectedCount()
        {
            // Arrange
            var pageSize = _VeryLongPageSize; // заведомо большой размер страницы, чтобы пагинация не применялась

            // Act
            var result = await _eventService.GetEventsAsync(null, null, null, 1, pageSize);

            // Assert
            Assert.Equal(result.TotalCount, result.Items.Count());
        }

        [Fact]
        public async Task GetEventById_IfExists_ReturnsNotNull()
        {
            // Arrange
            var id = _testGuid;

            // Act
            var result = await _eventService.GetEventByIdAsync(id);

            // Assert
            Assert.NotNull(result);
        }

        [Fact]
        public async Task GetEventById_IfNotExists_ThrowsNotFoundException()
        {
            // Arrange
            var id = _zeroGuid;

            // Act & Assert
            await Assert.ThrowsAsync<NotFoundException>(() => _eventService.GetEventByIdAsync(id));
        }

        [Fact]
        public async Task CreateEvent_OneEvent_ReturnsId()
        {
            // Arrange
            var createEvent = new CreateEventDto() 
            { 
                Title = "Свинг белой ночи", 
                Description = "Ежегодный джазовый фестиваль в СПб", 
                StartAt = Convert.ToDateTime("2026-07-02"), 
                EndAt = Convert.ToDateTime("2026-07-05"), 
                TotalSeats = 200
            };

            // Act
            var dto = await _eventService.CreateEventAsync(createEvent);

            // Assert
            Assert.True(dto.Id != _zeroGuid);
        }

        [Fact]
        public async Task CreateEvent_IfTitleIsNull_ThrowsValidationException()
        {
            // Arrange
            var createEvent = new CreateEventDto() 
            { 
                Title = null, 
                Description = "Ежегодный джазовый фестиваль в СПб", 
                StartAt = Convert.ToDateTime("2026-07-02"), 
                EndAt = Convert.ToDateTime("2026-07-05"), 
                TotalSeats = 200
            };

            // Act
            var exception = await Assert.ThrowsAsync<ValidationException>(() => _eventService.CreateEventAsync(createEvent));

            // Act & Assert
            Assert.Contains("Title", exception.Errors.Keys);
        }

        [Fact]
        public async Task CreateEvent_IfTitleIsEmpty_ThrowsValidationException()
        {
            // Arrange
            var createEvent = new CreateEventDto() 
            { 
                Title = "   ", 
                Description = "Ежегодный джазовый фестиваль в СПб", 
                StartAt = Convert.ToDateTime("2026-07-02"), 
                EndAt = Convert.ToDateTime("2026-07-05"), 
                TotalSeats = 200 
            };

            // Act
            var exception = await Assert.ThrowsAsync<ValidationException>(() => _eventService.CreateEventAsync(createEvent));

            // Act & Assert
            Assert.Contains("Title", exception.Errors.Keys);
        }

        [Fact]
        public async Task CreateEvent_IfStartAtIsNull_ThrowsValidationException()
        {
            // Arrange
            var createEvent = new CreateEventDto() 
            { 
                Title = "Свинг белой ночи", 
                Description = "Ежегодный джазовый фестиваль в СПб", 
                StartAt = null, 
                EndAt = Convert.ToDateTime("2026-07-05"), 
                TotalSeats = 200
            };

            // Act
            var exception = await Assert.ThrowsAsync<ValidationException>(() => _eventService.CreateEventAsync(createEvent));

            // Act & Assert
            Assert.Contains("StartAt", exception.Errors.Keys);
        }

        [Fact]
        public async Task CreateEvent_IfEndAtIsNull_ThrowsValidationException()
        {
            // Arrange
            var createEvent = new CreateEventDto() 
            { 
                Title = "Свинг белой ночи", 
                Description = "Ежегодный джазовый фестиваль в СПб", 
                StartAt = Convert.ToDateTime("2026-07-02"), 
                EndAt = null, 
                TotalSeats = 200
            };

            // Act
            var exception = await Assert.ThrowsAsync<ValidationException>(() => _eventService.CreateEventAsync(createEvent));

            // Act & Assert
            Assert.Contains("EndAt", exception.Errors.Keys);
        }

        [Fact]
        public async Task CreateEvent_IfEndAtBeforeStartAt_ThrowsValidationException()
        {
            // Arrange
            var createEvent = new CreateEventDto() 
            { 
                Title = "Свинг белой ночи", 
                Description = "Ежегодный джазовый фестиваль в СПб", 
                StartAt = Convert.ToDateTime("2026-07-05"), 
                EndAt = Convert.ToDateTime("2026-07-02"), 
                TotalSeats = 200
            };

            // Act
            var exception = await Assert.ThrowsAsync<ValidationException>(() => _eventService.CreateEventAsync(createEvent));

            // Act & Assert
            Assert.Contains("EndAt", exception.Errors.Keys);
        }

        [Fact]
        public async Task UpdateEvent_IfExists_ReturnsUpdated()
        {
            // Arrange
            var id = _testGuid;
            var updateEvent = new UpdateEventDto() 
            { 
                Title = "Свинг белой ночи", 
                Description = "Ежегодный джазовый фестиваль в СПб", 
                StartAt = Convert.ToDateTime("2026-07-02"), 
                EndAt = Convert.ToDateTime("2026-07-05")
            };

            // Act
            var result = await _eventService.UpdateEventAsync(id, updateEvent);

            // Assert
            Assert.NotNull(result);
            Assert.Equal(updateEvent.Title, result.Title);
            Assert.Equal(updateEvent.Description, result.Description);
            Assert.Equal(updateEvent.StartAt, result.StartAt);
            Assert.Equal(updateEvent.EndAt, result.EndAt);
        }

        [Fact]
        public async Task UpdateEvent_IfNotExists_ThrowsNotFoundException()
        {
            // Arrange
            var id = _zeroGuid;
            var updateEvent = new UpdateEventDto() 
            { 
                Title = "Свинг белой ночи", 
                Description = "Ежегодный джазовый фестиваль в СПб", 
                StartAt = Convert.ToDateTime("2026-07-02"), 
                EndAt = Convert.ToDateTime("2026-07-05")
            };

            // Act & Assert
            await Assert.ThrowsAsync<NotFoundException>(() => _eventService.UpdateEventAsync(_zeroGuid, updateEvent));
        }

        [Fact]
        public async Task UpdateEvent_IfTitleIsNull_ThrowsValidationException()
        {
            // Arrange
            var id = _testGuid;
            var updateEvent = new UpdateEventDto() 
            { 
                Title = null, 
                Description = "Ежегодный джазовый фестиваль в СПб", 
                StartAt = Convert.ToDateTime("2026-07-02"), 
                EndAt = Convert.ToDateTime("2026-07-05")
            };

            // Act
            var exception = await Assert.ThrowsAsync<ValidationException>(() => _eventService.UpdateEventAsync(id, updateEvent));

            // Act & Assert
            Assert.Contains("Title", exception.Errors.Keys);
        }

        [Fact]
        public async Task UpdateEvent_IfTitleIsEmpty_ThrowsValidationException()
        {
            // Arrange
            var id = _testGuid;
            var updateEvent = new UpdateEventDto() 
            { 
                Title = "    ", 
                Description = "Ежегодный джазовый фестиваль в СПб", 
                StartAt = Convert.ToDateTime("2026-07-02"), 
                EndAt = Convert.ToDateTime("2026-07-05")
            };

            // Act
            var exception = await Assert.ThrowsAsync<ValidationException>(() => _eventService.UpdateEventAsync(id, updateEvent));

            // Act & Assert
            Assert.Contains("Title", exception.Errors.Keys);
        }

        [Fact]
        public async Task UpdateEvent_IfStartAtIsNull_ThrowsValidationException()
        {
            // Arrange
            var id = _testGuid;
            var updateEvent = new UpdateEventDto() 
            { 
                Title = "Свинг белой ночи", 
                Description = "Ежегодный джазовый фестиваль в СПб", 
                StartAt = null, 
                EndAt = Convert.ToDateTime("2026-07-02")
            };

            // Act
            var exception = await Assert.ThrowsAsync<ValidationException>(() => _eventService.UpdateEventAsync(id, updateEvent));

            // Act & Assert
            Assert.Contains("StartAt", exception.Errors.Keys);
        }

        [Fact]
        public async Task UpdateEvent_IfEndAtIsNull_ThrowsValidationException()
        {
            // Arrange
            var id = _testGuid;
            var updateEvent = new UpdateEventDto() 
            { 
                Title = "Свинг белой ночи", 
                Description = "Ежегодный джазовый фестиваль в СПб", 
                StartAt = Convert.ToDateTime("2026-07-02"), 
                EndAt = null
            };

            // Act
            var exception = await Assert.ThrowsAsync<ValidationException>(() => _eventService.UpdateEventAsync(id, updateEvent));

            // Act & Assert
            Assert.Contains("EndAt", exception.Errors.Keys);
        }

        [Fact]
        public async Task UpdateEvent_IfEndAtBeforeStartAt_ThrowsValidationException()
        {
            // Arrange
            var id = _testGuid;
            var updateEvent = new UpdateEventDto() 
            { 
                Title = "Свинг белой ночи", 
                Description = "Ежегодный джазовый фестиваль в СПб", 
                StartAt = Convert.ToDateTime("2026-07-05"), 
                EndAt = Convert.ToDateTime("2026-07-02")
            };

            // Act
            var exception = await Assert.ThrowsAsync<ValidationException>(() => _eventService.UpdateEventAsync(id, updateEvent));

            // Act & Assert
            Assert.Contains("EndAt", exception.Errors.Keys);
        }

        [Fact]
        public async Task DeleteEvent_IfExists_DoesNotContainEventWithDeletedId()
        {
            // Arrange
            var id = _testGuidToDelete;
            var pageSize = _VeryLongPageSize; // заведомо большой размер страницы, чтобы пагинация не применялась

            // Act
            await _eventService.DeleteAsync(id);
            var result = await _eventService.GetEventsAsync(null, null, null, 1, pageSize);

            // Assert
            Assert.DoesNotContain(id, result.Items.Select(e => e.Id));
        }
    }
}