using EventApi.Application;
using EventApi.Application.Bookings;
using EventApi.Application.Common;
using EventApi.Application.Events;
using EventApi.DataAccess.Persistence;
using EventApi.DataAccess.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Text;

namespace EventApi.Tests
{
    //[CollectionDefinition("GlobalCollection")]
    //public class GlobalCollection : ICollectionFixture<EventApiFixture> { }

    public class EventApiFixture : IDisposable
    {
        private readonly string connectionString;
        private readonly SqliteConnection connection;
        private readonly DbContextOptions<AppDbContext> options;
        public ServiceProvider serviceProvider { get; set; }

        public Guid zeroGuid = Guid.Parse("00000000-0000-0000-0000-000000000000");
        public Guid testEventGuid { get; set; }
        public Guid testEventGuidToDelete { get; set; }


        private readonly List<CreateEventDto> _initStore = [
            new CreateEventDto() { Title = "Джем-сэшн", Description = "Константин Хазанович", StartAt = Convert.ToDateTime("2026-10-06T19:00:00+03"), EndAt = Convert.ToDateTime("2026-10-06T21:00:00+03"), TotalSeats = 20},
            new CreateEventDto() { Title = "Романтический джаз", Description = "Эльвира Трафова", StartAt = Convert.ToDateTime("2026-10-07T19:00:00+03"), EndAt = Convert.ToDateTime("2026-10-07T21:00:00+03"), TotalSeats = 20},
            new CreateEventDto() { Title = "Петербургские мотивы", Description = "Ильдар Казаханов и его бэнд", StartAt = Convert.ToDateTime("2026-10-08T19:00:00+03"), EndAt = Convert.ToDateTime("2026-10-08T21:00:00+03"), TotalSeats = 20},
            new CreateEventDto() { Title = "Джазовые портреты вокалистов", Description = "Звезды мирового джаза", StartAt = Convert.ToDateTime("2026-10-09T19:00:00+03"), EndAt = Convert.ToDateTime("2026-10-09T21:00:00+03"), TotalSeats = 20},
            new CreateEventDto() { Title = "Сказки Чижика", Description = "Цикл джазовых сказок для самых маленьких", StartAt = Convert.ToDateTime("2026-10-10T12:00:00+03"), EndAt = Convert.ToDateTime("2026-10-10T14:00:00+03"), TotalSeats = 20},
            new CreateEventDto() { Title = "Вечер памяти Станислава Говорухина", Description = "", StartAt = Convert.ToDateTime("2026-10-11T18:00:00+03"), EndAt = Convert.ToDateTime("2026-10-11T20:30:00+03"), TotalSeats = 20},
            new CreateEventDto() { Title = "Весь этот джаз", Description = "Денис Кузьмин и ансамбль", StartAt = Convert.ToDateTime("2026-10-12T19:00:00+03"), EndAt = Convert.ToDateTime("2026-10-12T21:00:00+03"), TotalSeats = 20},
            new CreateEventDto() { Title = "Джем-сэшн", Description = "Константин Хазанович", StartAt = Convert.ToDateTime("2026-10-20T19:00:00+03"), EndAt = Convert.ToDateTime("2026-10-20T21:00:00+03"), TotalSeats = 20},
            new CreateEventDto() { Title = "Лэтин джаз", Description = "Концерт программы", StartAt = Convert.ToDateTime("2026-10-22T19:00:00+03"), EndAt = Convert.ToDateTime("2026-10-22T21:00:00+03"), TotalSeats = 20},
            new CreateEventDto() { Title = "Традиционный джаз и свинг", Description = "", StartAt = Convert.ToDateTime("2026-10-24T19:00:00+03"), EndAt = Convert.ToDateTime("2026-10-24T21:00:00+03"), TotalSeats = 20},
            new CreateEventDto() { Title = "Губная гармоника в джазе", Description = "", StartAt = Convert.ToDateTime("2026-10-27T19:00:00+03"), EndAt = Convert.ToDateTime("2026-10-27T21:00:00+03"), TotalSeats = 20},
            new CreateEventDto() { Title = "Трибьют Фрэнку Синатре", Description = "", StartAt = Convert.ToDateTime("2026-10-30T19:00:00+03"), EndAt = Convert.ToDateTime("2026-10-30T21:00:00+03"), TotalSeats = 20}
            ];

        public EventApiFixture()
        {
            // Регистрируем коллекцию сервисов
            var services = new ServiceCollection();

            // Добавляем логирование в консоль
            Console.OutputEncoding = Encoding.UTF8;
            services.AddLogging(builder =>
            {
                builder.AddConsole(); // Добавляем вывод в консоль
                builder.SetMinimumLevel(LogLevel.Information); // Минимальный уровень
            });

            // Для юнит тестов используем SqlLite (версия "в памяти"), инициализируем ее соединение и контекст
            var dbName = $"TestDb_{Guid.NewGuid():N}";
            connectionString = $"DataSource={dbName};Mode=Memory;Cache=Shared;Default Timeout=30";
            connection = new SqliteConnection(connectionString);
            //connection = new SqliteConnection("DataSource=:memory:");
            connection.Open();

            options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(connection)
                .Options;
            services.AddDbContext<AppDbContext>(options =>
                options
                .UseSqlite(connectionString)
                .AddInterceptors(new SqliteLowerFunctionInterceptor())); // Для корректной работы с кириллицей в SqlLite

            // 06.12.2026: отказался от EF.InMemory провадера в пользу SqlLite, т.к. последний это полноценная БД и умеет работать с транзакциями + транслирует больше методов 
            // (например, )
            //// БД контекст (отдельная БД для каждого тестового класса, обеспечивается уникальным именем)
            //var dbName = Guid.NewGuid().ToString();
            //services.AddDbContext<AppDbContext>(options => options
            //    .UseInMemoryDatabase(dbName)
            //    .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)));

            // Собственные сервисы, взаимодействие которых тестируем
            services.AddScoped<IUnitOfWork, UnitOfWork>();
            services.AddScoped<IEventRepository, EventRepository>();
            services.AddScoped<IBookingRepository, BookingRepository>();
            services.AddScoped<IEventService, EventService>();
            services.AddScoped<IBookingService, BookingService>();
            services.AddHostedService<BookingProcessingService>();

            // Создаем сервис провайдер
            serviceProvider = services.BuildServiceProvider();

            // Инициализируем схему БД и заполняем тестовую коллеекцию событий
            ResetAndSeed();

            Console.WriteLine("EventApiFixture() constructor called.");
        }

        public void Dispose()
        {
            serviceProvider.Dispose();
            connection.Dispose();
        }

        public AppDbContext CreateContext() => new(options);

        public void ResetAndSeed()
        {
            using var scope = serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            context.Database.EnsureDeleted();
            context.Database.EnsureCreated();

            // Запрашиваем EventService
            var eventService = scope.ServiceProvider.GetRequiredService<IEventService>();
            // Заполняем тестовую коллекцию событий (используется в тестах пагинации и фильтрации событий + отдельные события в ряде других тестов)
            InitEvents(eventService);

            // Сохраняем Id выбранных события для тестов, когда событие должно быть для штатного выполнения (testEventGuid),
            // и для тестов на удаление события или связанные действия если событие удалено (testEventGuidToDelete).
            testEventGuid = GetEventIdByTitle(eventService, "Романтический джаз");
            testEventGuidToDelete = GetEventIdByTitle(eventService, "Джем-сэшн");
        }

        private void InitEvents(IEventService eventService)
        {
            foreach (var evnt in _initStore)
                eventService.CreateEventAsync(evnt, CancellationToken.None);

            Console.WriteLine("EventApiFixture.InitEvents() called.");
        }

        private Guid GetEventIdByTitle(IEventService eventService, string title)
        {
            var events = eventService.GetEventsAsync(title, null, null, 1, 1000000, CancellationToken.None).Result;
            var evnt = events.Items.FirstOrDefault(e => e.Title == title);
            return evnt != null ? evnt.Id : zeroGuid;
        }
    }
}
