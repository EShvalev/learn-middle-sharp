using EventApi.Application.Events;
using EventApi.DataAccess;
using EventApi.Models.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace EventApi.IntegrationTests
{
    [Collection("GlobalCollection")]
    public class EventRepositoryTests : IDisposable
    {
        private readonly EventApiFixture _fixture;
        private readonly IServiceProvider _serviceProvider;
        private readonly IServiceScope _scope;
        private readonly IEventRepository _eventRepo;
        private readonly IUnitOfWork _unitOfWork;
        private readonly Guid _zeroGuid;

        public EventRepositoryTests(EventApiFixture fixture)
        {
            _fixture = fixture;
            _serviceProvider = fixture.serviceProvider;

            _scope = _serviceProvider.CreateScope();
            _eventRepo = _scope.ServiceProvider.GetRequiredService<IEventRepository>();
            _unitOfWork = _scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            _zeroGuid = fixture.zeroGuid;
        }

        public void Dispose()
        {
            _scope.Dispose();
        }

        public static DateTime ToUtcDateTime(string dateTime) => EventApiFixture.ToUtcDateTime(dateTime);

        [Fact]
        public async Task CreateEvent_SavesToDatabase_Success()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();

            var createEvent = Event.Create(
                title: "Тестовое событие",
                description: "описание...",
                startAt: ToUtcDateTime("2026-12-10T12:00+3:00"),
                endAt: ToUtcDateTime("2026-12-10T15:00+3:00"),
                totalSeats: 20,
                withValidation: true
            );

            // Act
            await _eventRepo.CreateAsync(createEvent);
            await _unitOfWork.SaveChangesAsync();

            // Assert
            await using var verifyCtx = _fixture.CreateScopedContext();
            var eventRepo = verifyCtx.Scope.ServiceProvider.GetRequiredService<IEventRepository>();
            var saved = await eventRepo.GetByIdAsync(createEvent.Id);

            Assert.NotNull(saved);
            Assert.Equal("Тестовое событие", saved.Title);
            Assert.Equal(20, saved.TotalSeats);
        }

        [Fact]
        public async Task CreateEvent_IfEventIsNull_ThrowsArgumentNullException()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();

            Event createEvent = null!;

            // Act & Assert
            var exception = await Assert.ThrowsAsync<ArgumentNullException>(() => _eventRepo.CreateAsync(createEvent));
        }

        [Fact]
        public async Task CreateEvent_DuplicateId_ThrowsDbUpdateException()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();
            await using var context = _fixture.CreateContext();

            var createEvent = Event.Create(
                title: "Тестовое событие",
                description: "описание...",
                startAt: ToUtcDateTime("2026-12-10T12:00+3:00"),
                endAt: ToUtcDateTime("2026-12-10T15:00+3:00"),
                totalSeats: 20,
                withValidation: true
            );

            // Act
            // Добавляем первый раз
            await _eventRepo.CreateAsync(createEvent);
            await _unitOfWork.SaveChangesAsync();
            // Чистим ChangeTracker
            context.ChangeTracker.Clear();

            // Act & Assert
            var exception = await Assert.ThrowsAsync<DbUpdateException>(async () =>
            {
                // Пытаемся добавить событие еще раз. Оно уже в БД, попытка вставить с тем же Id должна выбросить исключение (нарушение уникальности по ключевому полю).
                await _eventRepo.CreateAsync(createEvent);
                await _unitOfWork.SaveChangesAsync();
            }
            );

            // Act & Assert
            Assert.IsType<PostgresException>(exception.InnerException);
            Assert.Contains("duplicate key value", exception.InnerException.Message);
        }

        [Fact]
        public async Task UpdateEvent_SavesToDatabase_Success()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();
            await using var context = _fixture.CreateContext();

            var createEvent = Event.Create(
                title: "Тестовое событие",
                description: "описание...",
                startAt: ToUtcDateTime("2026-12-10T12:00+3:00"),
                endAt: ToUtcDateTime("2026-12-10T15:00+3:00"),
                totalSeats: 20,
                withValidation: true
            );

            // Act
            await _eventRepo.CreateAsync(createEvent);
            await _unitOfWork.SaveChangesAsync();

            var updateEvent = createEvent.Update(
                title: "Тестовое событие (обновлено)",
                description: "описание...  (обновлено)",
                startAt: ToUtcDateTime("2026-12-11T12:00+3:00"),
                endAt: ToUtcDateTime("2026-12-11T15:00+3:00"),
                withValidation: true
            );

            await _unitOfWork.SaveChangesAsync();

            // Assert
            await using var verifyCtx = _fixture.CreateScopedContext();
            var eventRepo = verifyCtx.Scope.ServiceProvider.GetRequiredService<IEventRepository>();
            var updated = await eventRepo.GetByIdAsync(createEvent.Id);

            Assert.NotNull(updated);
            Assert.Equal("Тестовое событие (обновлено)", updated.Title);
            Assert.Equal("описание...  (обновлено)", updated.Description);
            Assert.Equal(ToUtcDateTime("2026-12-11T12:00+3:00"), updated.StartAt);
            Assert.Equal(20, updated.TotalSeats);
        }

        [Fact]
        public async Task UpdateEvent_IfEventIsNull_ThrowsArgumentNullException()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();

            Event createEvent = null!;

            // Act & Assert
            var exception = await Assert.ThrowsAsync<ArgumentNullException>(() => _eventRepo.CreateAsync(createEvent));
        }

        [Fact]
        public async Task DeleteEvent_ExistingEvent_Success()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();

            var createEvent = Event.Create(
                title: "Тестовое событие",
                description: "описание...",
                startAt: ToUtcDateTime("2026-12-10T12:00+3:00"),
                endAt: ToUtcDateTime("2026-12-10T15:00+3:00"),
                totalSeats: 20,
                withValidation: true
            );

            // Act
            await _eventRepo.CreateAsync(createEvent);
            await _unitOfWork.SaveChangesAsync();

            await _eventRepo.DeleteAsync(createEvent);
            await _unitOfWork.SaveChangesAsync();

            // Assert
            await using var verifyCtx = _fixture.CreateScopedContext();
            var eventRepo = verifyCtx.Scope.ServiceProvider.GetRequiredService<IEventRepository>();
            var deleted = await eventRepo.GetByIdAsync(createEvent.Id);

            Assert.Null(deleted);
        }

        [Fact]
        public async Task DeleteEvent_IfEventIsNull_ThrowsArgumentNullException()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();

            Event createEvent = null!;

            // Act & Assert
            var exception = await Assert.ThrowsAsync<ArgumentNullException>(() => _eventRepo.DeleteAsync(createEvent));
        }

        [Fact]
        public async Task DeleteEvent_DeletedAlready_ThrowsDbUpdateConcurrencyException()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();
            await using var context = _fixture.CreateContext();

            var createEvent = Event.Create(
                title: "Тестовое событие",
                description: "описание...",
                startAt: ToUtcDateTime("2026-12-10T12:00+3:00"),
                endAt: ToUtcDateTime("2026-12-10T15:00+3:00"),
                totalSeats: 20,
                withValidation: true
            );

            // Act
            // Добавляем первый раз
            await _eventRepo.CreateAsync(createEvent);
            await _unitOfWork.SaveChangesAsync();
            // Чистим ChangeTracker
            context.ChangeTracker.Clear();

            // Удаляем событие
            await _eventRepo.DeleteAsync(createEvent);
            await _unitOfWork.SaveChangesAsync();
            // Чистим ChangeTracker
            context.ChangeTracker.Clear();

            // Act & Assert
            var exception = await Assert.ThrowsAsync<DbUpdateConcurrencyException>(async () =>
            {
                // Пытаемся удалить уже отсутствующее событие.
                await _eventRepo.DeleteAsync(createEvent);
                await _unitOfWork.SaveChangesAsync();
            }
            );
        }

        [Fact]
        public async Task ExistsEvent_ExistingEvent_Success()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();

            var createEvent = Event.Create(
                title: "Тестовое событие",
                description: "описание...",
                startAt: ToUtcDateTime("2026-12-10T12:00+3:00"),
                endAt: ToUtcDateTime("2026-12-10T15:00+3:00"),
                totalSeats: 20,
                withValidation: true
            );

            // Act
            await _eventRepo.CreateAsync(createEvent);
            await _unitOfWork.SaveChangesAsync();

            // Assert
            await using var verifyCtx = _fixture.CreateScopedContext();
            var eventRepo = verifyCtx.Scope.ServiceProvider.GetRequiredService<IEventRepository>();
            var exists = await eventRepo.ExistsAsync(createEvent.Id);

            Assert.True(exists);
        }

        [Fact]
        public async Task ExistsEvent_NotExistingEvent_Failure()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();

            // Act & Assert
            await using var verifyCtx = _fixture.CreateScopedContext();
            var eventRepo = verifyCtx.Scope.ServiceProvider.GetRequiredService<IEventRepository>();
            var exists = await eventRepo.ExistsAsync(_zeroGuid);

            Assert.False(exists);
        }

        [Fact]
        public async Task TryReserveSeats_EnoughSeats_DecreaseAvailableSeats()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();
            var initSeats = 20;

            var createEvent = Event.Create(
                title: "Тестовое событие",
                description: "описание...",
                startAt: ToUtcDateTime("2026-12-10T12:00+3:00"),
                endAt: ToUtcDateTime("2026-12-10T15:00+3:00"),
                totalSeats: initSeats,
                withValidation: true
            );

            // Act
            await _eventRepo.CreateAsync(createEvent);
            await _unitOfWork.SaveChangesAsync();

            var reserveSeats = 5;
            await _eventRepo.TryReserveSeatsAsync(createEvent.Id, reserveSeats);
            await _unitOfWork.SaveChangesAsync();

            // Assert
            await using var verifyCtx = _fixture.CreateScopedContext();
            var eventRepo = verifyCtx.Scope.ServiceProvider.GetRequiredService<IEventRepository>();
            var evnt = await eventRepo.GetByIdAsync(createEvent.Id);

            Assert.Equal(initSeats - reserveSeats, evnt!.AvailableSeats);
        }

        [Fact]
        public async Task TryReserveSeats_NotEnoughSeats_NotChangedAvailableSeats()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();
            var initSeats = 20;

            var createEvent = Event.Create(
                title: "Тестовое событие",
                description: "описание...",
                startAt: ToUtcDateTime("2026-12-10T12:00+3:00"),
                endAt: ToUtcDateTime("2026-12-10T15:00+3:00"),
                totalSeats: initSeats,
                withValidation: true
            );

            // Act
            await _eventRepo.CreateAsync(createEvent);
            await _unitOfWork.SaveChangesAsync();

            var reserveSeats = 25;
            await _eventRepo.TryReserveSeatsAsync(createEvent.Id, reserveSeats);
            await _unitOfWork.SaveChangesAsync();

            // Assert
            await using var verifyCtx = _fixture.CreateScopedContext();
            var eventRepo = verifyCtx.Scope.ServiceProvider.GetRequiredService<IEventRepository>();
            var evnt = await eventRepo.GetByIdAsync(createEvent.Id);

            Assert.Equal(initSeats, evnt!.AvailableSeats);
        }

        [Fact]
        public async Task TryReleaseSeats_NotExceedTotalSeats_IncreaseAvailableSeats()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();
            var initSeats = 20;

            var createEvent = Event.Create(
                title: "Тестовое событие",
                description: "описание...",
                startAt: ToUtcDateTime("2026-12-10T12:00+3:00"),
                endAt: ToUtcDateTime("2026-12-10T15:00+3:00"),
                totalSeats: initSeats,
                withValidation: true
            );

            // Act
            await _eventRepo.CreateAsync(createEvent);
            await _unitOfWork.SaveChangesAsync();

            var reserveSeats = 5;
            await _eventRepo.TryReserveSeatsAsync(createEvent.Id, reserveSeats);
            await _unitOfWork.SaveChangesAsync();

            await using var verifyCtx = _fixture.CreateScopedContext();
            var eventRepo = verifyCtx.Scope.ServiceProvider.GetRequiredService<IEventRepository>();
            var unitOfWork = verifyCtx.Scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            // Act & Assert
            var evnt = await eventRepo.GetByIdAsync(createEvent.Id);
            var availSeatsAfterReserve = evnt!.AvailableSeats;
            Assert.Equal(initSeats - reserveSeats, availSeatsAfterReserve);

            var releaseSeats = 3;
            await eventRepo.TryReleaseSeatsAsync(createEvent.Id, releaseSeats);
            await unitOfWork.SaveChangesAsync();
            // Чистим ChangeTracker
            verifyCtx.Context.ChangeTracker.Clear();

            // Assert
            var evntAfter = await eventRepo.GetByIdAsync(createEvent.Id);

            Assert.Equal(availSeatsAfterReserve + releaseSeats, evntAfter!.AvailableSeats);
        }

        [Fact]
        public async Task TryReleaseSeats_ExceedTotalSeats_NotChangedAvailableSeats()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();
            var initSeats = 20;

            var createEvent = Event.Create(
                title: "Тестовое событие",
                description: "описание...",
                startAt: ToUtcDateTime("2026-12-10T12:00+3:00"),
                endAt: ToUtcDateTime("2026-12-10T15:00+3:00"),
                totalSeats: initSeats,
                withValidation: true
            );

            // Act
            await _eventRepo.CreateAsync(createEvent);
            await _unitOfWork.SaveChangesAsync();

            // Act & Assert
            var reserveSeats = 5;
            await _eventRepo.TryReserveSeatsAsync(createEvent.Id, reserveSeats);
            await _unitOfWork.SaveChangesAsync();

            await using var verifyCtx = _fixture.CreateScopedContext();
            var eventRepo = verifyCtx.Scope.ServiceProvider.GetRequiredService<IEventRepository>();
            var unitOfWork = verifyCtx.Scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var evnt = await eventRepo.GetByIdAsync(createEvent.Id);
            var availSeatsAfterReserve = evnt!.AvailableSeats;
            Assert.Equal(initSeats - reserveSeats, availSeatsAfterReserve);

            var releaseSeats = 30;
            await eventRepo.TryReleaseSeatsAsync(createEvent.Id, releaseSeats);
            await unitOfWork.SaveChangesAsync();
            // Чистим ChangeTracker
            verifyCtx.Context.ChangeTracker.Clear();

            // Assert
            evnt = await eventRepo.GetByIdAsync(createEvent.Id);

            Assert.Equal(availSeatsAfterReserve, evnt!.AvailableSeats);
        }
    }
}
