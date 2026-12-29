using EventApi.Application;
using EventApi.Application.Common;
using EventApi.Application.Events;
using EventApi.Application.Users;
using EventApi.Infrastructure;
using EventApi.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Logging;
using System.Text;
using Testcontainers.PostgreSql;

namespace EventApi.IntegrationTests
{
    [CollectionDefinition("GlobalCollection")]
    public class GlobalCollection : ICollectionFixture<EventApiFixture> { }

    public class EventApiFixture : IAsyncLifetime
    {
        // Создаем БД в контейнере PostgreSQL
        private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine")
            .WithDatabase("test_db") // чтобы не было конфликта с БД по умолчанию postgres при выполнении EnsureDeletedAsync()
            .Build();

        // Для тестирования контроллеров
        private WebApplicationFactory<EventApi.Presentation.Program> _factory = null!;
        public HttpClient HttpClient { get; private set; } = null!;
        
        public ServiceProvider serviceProvider { get; set; } = null!;

        public Guid zeroGuid = Guid.Parse("00000000-0000-0000-0000-000000000000");
        public Guid testEventGuid { get; set; }
        public Guid testEventGuidToDelete { get; set; }
        public Guid adminUserGuid { get; set; }
        public Guid simpleUserGuid { get; set; }

        private readonly List<CreateEventDto> _initStore = [
            new CreateEventDto() { Title = "Джем-сэшн", Description = "Константин Хазанович", StartAt = ToUtcDateTime("2027-10-06T19:00:00+03"), EndAt = ToUtcDateTime("2027-10-06T21:00:00+03"), TotalSeats = 20},
            new CreateEventDto() { Title = "Романтический джаз", Description = "Эльвира Трафова", StartAt = ToUtcDateTime("2027-10-07T19:00:00+03"), EndAt = ToUtcDateTime("2027-10-07T21:00:00+03"), TotalSeats = 20},
            new CreateEventDto() { Title = "Петербургские мотивы", Description = "Ильдар Казаханов и его бэнд", StartAt = ToUtcDateTime("2027-10-08T19:00:00+03"), EndAt = ToUtcDateTime("2027-10-08T21:00:00+03"), TotalSeats = 20},
            new CreateEventDto() { Title = "Джазовые портреты вокалистов", Description = "Звезды мирового джаза", StartAt = ToUtcDateTime("2027-10-09T19:00:00+03"), EndAt = ToUtcDateTime("2027-10-09T21:00:00+03"), TotalSeats = 20},
            new CreateEventDto() { Title = "Сказки Чижика", Description = "Цикл джазовых сказок для самых маленьких", StartAt = ToUtcDateTime("2027-10-10T12:00:00+03"), EndAt = ToUtcDateTime("2027-10-10T14:00:00+03"), TotalSeats = 20},
            new CreateEventDto() { Title = "Вечер памяти Станислава Говорухина", Description = "", StartAt = ToUtcDateTime("2027-10-11T18:00:00+03"), EndAt = ToUtcDateTime("2027-10-11T20:30:00+03"), TotalSeats = 20},
            new CreateEventDto() { Title = "Весь этот джаз", Description = "Денис Кузьмин и ансамбль", StartAt = ToUtcDateTime("2027-10-12T19:00:00+03"), EndAt = ToUtcDateTime("2027-10-12T21:00:00+03"), TotalSeats = 20},
            new CreateEventDto() { Title = "Джем-сэшн", Description = "Константин Хазанович", StartAt = ToUtcDateTime("2027-10-20T19:00:00+03"), EndAt = ToUtcDateTime("2027-10-20T21:00:00+03"), TotalSeats = 20},
            new CreateEventDto() { Title = "Лэтин джаз", Description = "Концерт программы", StartAt = ToUtcDateTime("2027-10-22T19:00:00+03"), EndAt = ToUtcDateTime("2027-10-22T21:00:00+03"), TotalSeats = 20},
            new CreateEventDto() { Title = "Традиционный джаз и свинг", Description = "", StartAt = ToUtcDateTime("2027-10-24T19:00:00+03"), EndAt = ToUtcDateTime("2027-10-24T21:00:00+03"), TotalSeats = 20},
            new CreateEventDto() { Title = "Губная гармоника в джазе", Description = "", StartAt = ToUtcDateTime("2027-10-27T19:00:00+03"), EndAt = ToUtcDateTime("2027-10-27T21:00:00+03"), TotalSeats = 20},
            new CreateEventDto() { Title = "Трибьют Фрэнку Синатре", Description = "", StartAt = ToUtcDateTime("2027-10-30T19:00:00+03"), EndAt = ToUtcDateTime("2027-10-30T21:00:00+03"), TotalSeats = 20}
            ];

        public EventApiFixture()
        {
            Console.WriteLine("EventApiFixture() constructor called.");
        }

        public async Task InitializeAsync()
        {
            await _postgres.StartAsync();

            // 
            var testSettings = new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = _postgres.GetConnectionString(),
                ["JwtSettings:Secret"] = "SecretKeyForIntegrationTestingOnly76543210",
                ["JwtSettings:Issuer"] = "EventApiTest",
                ["JwtSettings:Audience"] = "EventApiTest.Clients",
                ["JwtSettings:AccessTokenExpirationMinutes"] = "60"
            };

            //  Настраиваем WebApplicationFactory для тестов контроллеров
            _factory = new WebApplicationFactory<EventApi.Presentation.Program>()
                .WithWebHostBuilder(builder =>
                {
                    builder.UseEnvironment(Environments.Development);

                    foreach (var kv in testSettings)
                        builder.UseSetting(kv.Key, kv.Value);

                    // Отказался от ConfigureAppConfiguration в пользу UseSetting, т.к. последние гарантированно перекрывают appsettings.Development.json до вызова Program.cs,
                    // предотвращая конфликт использования разных секретов разными сервисами (один сервис взял ключ из appsettings.Development.json, а другой из testSettings).
                    //builder.ConfigureAppConfiguration((_, config) =>
                    //{
                    //    config.AddInMemoryCollection(testSettings);
                    //});
                });

            HttpClient = _factory.CreateClient();

            // Регистрируем коллекцию сервисов для тестов, не требующих контроллеров
            var services = new ServiceCollection();

            // Добавляем логирование в консоль
            Console.OutputEncoding = Encoding.UTF8;
            services.AddLogging(builder =>
            {
                builder.AddConsole(); // Добавляем вывод в консоль
                builder.SetMinimumLevel(LogLevel.Warning); // Минимальный уровень
            });

            // Задаем конфигурацию
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(testSettings)
                .Build();

            // Задаем окружение 
            var environment = new HostingEnvironment
            {
                EnvironmentName = Environments.Development
            };

            // Подключаем реальные слои без дублирования кода регистрации
            services.AddApplication();
            services.AddInfrastructure(configuration, environment);

            // Presentation подключаем без лишних зависимостей
            // Регистрируем сервисы для запроса данных текущего пользователя
            services.AddScoped<TestCurrentUser>(sp =>
            {
                var user = new TestCurrentUser();
                user.SetUser(simpleUserGuid, isAdmin: false);
                return user;
            });
            services.AddScoped<ICurrentUser>(sp => sp.GetRequiredService<TestCurrentUser>());

            // Создаем сервис провайдер
            serviceProvider = services.BuildServiceProvider();

            // Применяем миграции
            serviceProvider.ApplyMigrations();

            Console.WriteLine("EventApiFixture.InitializeAsync() completed.");
        }

        public async Task DisposeAsync()
        {
            HttpClient?.Dispose();
            if (_factory != null) await _factory.DisposeAsync();
            if (serviceProvider != null) await serviceProvider.DisposeAsync();
            await _postgres.DisposeAsync();
        }

        public HttpClient CreateHttpClient() => _factory.CreateClient();

        public AppDbContext CreateContext()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseNpgsql(_postgres.GetConnectionString(), npgsql => npgsql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName))
                .UseSnakeCaseNamingConvention()
                .Options;

            var context = new AppDbContext(options);
            return context;
        }

        public ScopedContext CreateScopedContext()
        {
            var scope = serviceProvider.CreateAsyncScope();
            return new ScopedContext(scope, scope.ServiceProvider.GetRequiredService<AppDbContext>());
        }

        public async Task ResetDatabaseAsync()
        {
            await using var context = CreateScopedContext();
            await context.Context.Database.EnsureDeletedAsync(); // без WithDatabase() в PostgreSqlContainer приводит к ошибке "cannot drop database"
            await context.Context.Database.MigrateAsync();
            //await context.Database.ExecuteSqlRawAsync(
            //    "TRUNCATE TABLE events, bookings RESTART IDENTITY CASCADE");

            // Запрашиваем UserService для создания тестовых пользователей
            var userService = context.Scope.ServiceProvider.GetRequiredService<IUserService>();
            var currentUser = context.Scope.ServiceProvider.GetRequiredService<TestCurrentUser>();
            await InitUsersAsync(userService, currentUser);

            // Запрашиваем EventService для создания тестовой коллекции событий
            var eventService = context.Scope.ServiceProvider.GetRequiredService<IEventService>();
            // Предзаполним список события в сервисе для тестирования выборок и пагинаций
            await InitEventsAsync(eventService);
        }

        public static DateTime ToUtcDateTime(string dateTime) => DateTimeOffset.Parse(dateTime).UtcDateTime;

        private async Task InitUsersAsync(IUserService userService, TestCurrentUser currentUser)
        {
            var adminUser = await userService.RegisterUserAsync(new CreateUserDto { Login = "SuperUser", Password = "passw0rd", Role = "Admin" }, CancellationToken.None);
            var simpleUser = await userService.RegisterUserAsync(new CreateUserDto { Login = "SimpleUser", Password = "pa$sword", Role = "User" }, CancellationToken.None);

            // Сохраняем Id тестовых пользователей
            adminUserGuid = adminUser.Id;
            simpleUserGuid = simpleUser.Id;

            // Настраиваем на реального созданного пользователя в роли User
            currentUser.SetUser(simpleUserGuid, false);

            Console.WriteLine("EventApiFixture.InitUsersAsync() called.");
        }

        private async Task InitEventsAsync(IEventService eventService)
        {
            foreach (var evnt in _initStore)
                await eventService.CreateEventAsync(evnt, CancellationToken.None);

            // Ищем Id выбранных события для тестов, когда событие должно быть для штатного выполнения (testEventGuid),
            // и для тестов на удаление события или связанные действия если событие удалено (testEventGuidToDelete).
            testEventGuid = await GetEventIdByTitleAsync(eventService, "Романтический джаз");
            testEventGuidToDelete = await GetEventIdByTitleAsync(eventService, "Джем-сэшн");

            Console.WriteLine("EventApiFixture.InitEvents() called.");
        }

        private async Task<Guid> GetEventIdByTitleAsync(IEventService eventService, string title)
        {
            var events = await eventService.GetEventsAsync(title, null, null, 1, 1000000, CancellationToken.None);
            var evnt = events.Items.FirstOrDefault(e => e.Title == title);
            return evnt != null ? evnt.Id : zeroGuid;
        }
    }
}
