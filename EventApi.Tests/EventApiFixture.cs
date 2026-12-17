using EventApi.Application;
using EventApi.Application.Events;
using EventApi.Infrastructure;
using EventApi.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Logging;
using System.Text;

namespace EventApi.Tests
{
    //[CollectionDefinition("GlobalCollection")]
    //public class GlobalCollection : ICollectionFixture<EventApiFixture> { }

    public class EventApiFixture : IDisposable
    {
        private readonly string connectionString;
        private readonly SqliteConnection keepAliveConnection;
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

            // Задаем конфигурацию
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    // В AddInfrastructure есть проверка на наличие строки подключения, 
                    // нужно передать заглушку, чтобы метод не упал с исключением до подмены
                    ["ConnectionStrings:DefaultConnection"] = "Host=dummy;Database=dummy"
                })
                .Build();

            // Задаем окружение 
            var environment = new HostingEnvironment
            {
                EnvironmentName = Environments.Development
            };

            // Подключаем реальные слои без дублирования кода регистрации
            services.AddApplication();
            services.AddInfrastructure(configuration, environment);

            // Удаляем регистрацию PostgreSQL DbContext и его настроек
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<AppDbContext>();

            // Удаляем провайдер EFCore для предотвращения ошибки "Only a single database provider can be registered in a service provider".
            // При добавлении AppDbContext с SQLite он будет перерегистрирован заново уже без конфликта.
            var efServices = services.Where(d => d.ServiceType.Namespace?.StartsWith("Microsoft.EntityFrameworkCore") == true).ToList();
            foreach (var service in efServices)
            {
                services.Remove(service);
            }

            // Для юнит тестов используем SQLite (версия "в памяти"), инициализируем ее соединение и контекст
            var dbName = $"TestDb_{Guid.NewGuid():N}";
            connectionString = $"DataSource={dbName};Mode=Memory;Cache=Shared;Default Timeout=30"; // вместо "DataSource=:memory:"

            // Это постоянно открытое подключение нужно, чтобы БД SQLite оставлась в памяти, а не удалялась после первого обращения
            keepAliveConnection = new SqliteConnection(connectionString);
            keepAliveConnection.Open();

            // Инициализируем options для последующего вызова CreateContext (см. ниже)
            options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(connectionString)
                .Options;

            // Регистрируем DbContext заново уже с SQLite и перехватчиками
            services.AddDbContext<AppDbContext>(options =>
                options
                .UseSqlite(connectionString)
                .AddInterceptors(new SqliteLowerFunctionInterceptor())); // Для корректной работы с кириллицей в SQLite

            // 06.12.2026: отказался от EF.InMemory провайдера в пользу SQLite, т.к. последний это полноценная БД и умеет работать с транзакциями + транслирует больше методов 
            // (например, ExecuteUpdateAsync)
            //// БД контекст (отдельная БД для каждого тестового класса, обеспечивается уникальным именем)
            //var dbName = Guid.NewGuid().ToString();
            //services.AddDbContext<AppDbContext>(options => options
            //    .UseInMemoryDatabase(dbName)
            //    .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)));

            // Создаем сервис провайдер
            serviceProvider = services.BuildServiceProvider();

            // Инициализируем схему БД и заполняем тестовую коллекцию событий
            ResetAndSeed();

            Console.WriteLine("EventApiFixture() constructor called.");
        }

        public void Dispose()
        {
            serviceProvider.Dispose();
            keepAliveConnection.Dispose();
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
