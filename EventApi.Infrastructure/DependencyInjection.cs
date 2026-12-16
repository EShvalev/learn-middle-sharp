using EventApi.Application.Bookings;
using EventApi.Application.Common;
using EventApi.Application.Events;
using EventApi.Infrastructure.Persistence;
using EventApi.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EventApi.Infrastructure
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddInfrastructure(
            this IServiceCollection services,
            IConfiguration configuration,
            IHostEnvironment environment)
        {
            var connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

            // Регистрируем AppDbContext (всегода Scoped)
            // Замечание: используем snake_case naming convention для генерации имен в БД PostgreSQL (это стандарт для данной СУБД).
            services.AddDbContext<AppDbContext>(options =>
            {
                options.UseNpgsql(
                    connectionString,
                    npgsqlOptions => npgsqlOptions.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName))
                        .UseSnakeCaseNamingConvention()
                    //.LogTo(Console.WriteLine, new[] { DbLoggerCategory.Database.Command.Name })
                    ;

                if (environment.IsDevelopment())
                {
                    options
                        .EnableDetailedErrors()
                        .EnableSensitiveDataLogging();
                }
            });

            // Регистрируем инфраструктурные сервисы как Scoped
            services.AddScoped<IUnitOfWork, UnitOfWork>();
            services.AddScoped<IEventRepository, EventRepository>();
            services.AddScoped<IBookingRepository, BookingRepository>();

            return services;
        }

        public static void ApplyMigrations(
            this IServiceProvider serviceProvider)
        {
            using var scope = serviceProvider.CreateScope();
            var logger = scope.ServiceProvider.GetRequiredService<ILogger<AppDbContext>>();

            try
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                dbContext.Database.Migrate();
            }
            catch (Exception ex)
            {
                logger.LogCritical(ex, "Не удалось подключиться к БД при запуске приложения. Проверьте, запущен ли docker контейнер БД.");
                throw;
            }
        }
    }
}
