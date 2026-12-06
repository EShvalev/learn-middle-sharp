using EventApi.Application;
using EventApi.Application.Bookings;
using EventApi.Application.Events;
using EventApi.DataAccess;
using EventApi.Presentation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventApi;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // Add services to the container.
        builder.Services.AddControllers()
            .ConfigureApiBehaviorOptions(options =>
            {
                // Оставляем автоматическую проверку валидации (options.SuppressModelStateInvalidFilter = true), настраиваем только единый формат ошибки + логирование.
                options.InvalidModelStateResponseFactory = context =>
                {
                    var errors = context.ModelState
                        .Where(kv => kv.Value?.Errors.Count > 0)
                        .ToDictionary(
                            kv => kv.Key,
                            kv => string.Join(";", kv.Value!.Errors.Select(e => e.ErrorMessage)));

                    var logger = context.HttpContext.RequestServices
                        .GetRequiredService<ILogger<Program>>();

                    var errorsString = string.Join(Environment.NewLine, errors.Select(kv => $"{kv.Key}: {kv.Value}"));

                    logger.LogError("Ошибка валидации: {errors}", errorsString);

                    var customResponse = new ProblemDetails
                    {
                        Status = StatusCodes.Status400BadRequest,
                        Title = "Ошибка валидации (ModelState)",
                        Detail = errorsString,
                        Type = "https://tools.ietf.org/html/rfc9110#section-15.5.1"
                    };

                    return new BadRequestObjectResult(customResponse);
                };
            });

        builder.Services.AddAuthorization();

        //builder.Services.AddSwaggerGen();
        builder.Services.AddOpenApi();

        // Регистрируем свои сервисы
        builder.Services.AddSingleton<IKeyedLockManager, KeyedLockManager>();
        builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
        builder.Services.AddScoped<IEventRepository, EventRepository>();
        builder.Services.AddScoped<IBookingRepository, BookingRepository>();
        builder.Services.AddScoped<IEventService, EventService>();
        builder.Services.AddScoped<IBookingService, BookingService>();

        builder.Services.AddHostedService<BookingProcessingService>();

        // Регистрируем AppDbContext
        // Замечание: используем snake_case naming convention для генерации имен в БД PostgreSQL (это стандарт для данной СУБД).
        var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
        builder.Services.AddDbContext<AppDbContext>(options =>
            {
                options
                .UseNpgsql(connectionString)
                .UseSnakeCaseNamingConvention()
                //.LogTo(Console.WriteLine, new[] { DbLoggerCategory.Database.Command.Name })
                ;

                if (builder.Environment.IsDevelopment())
                {
                    options
                        .EnableDetailedErrors()
                        .EnableSensitiveDataLogging();
                }
            });

        var app = builder.Build();

        // Регистрируем глобальный обработчик ошибок
        app.UseMiddleware<GlobalExceptionHandlingMiddleware>();

        // Configure the HTTP request pipeline.
        if (app.Environment.IsDevelopment())
        {
            //app.UseSwagger();
            //app.UseSwaggerUI();
            app.MapOpenApi();
            app.UseSwaggerUI(c => c.SwaggerEndpoint("/openapi/v1.json", "Open Api V1"));
        }

        // Гарантируем создание объектов БД, если еще не созданы
        try
        {
            using (var scope = app.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                db.Database.Migrate();
            }
            // 03.12.2026: убрал EnsureCreated, теперь БД создается через миграции.
            //using (var scope = app.Services.CreateScope())
            //{
            //    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            //    db.Database.EnsureCreated();
            //}
        }
        catch (Exception ex)
        {
            app.Logger.LogCritical(ex, "Не удалось подключиться к БД при запуске приложения. Проверьте, запущен ли docker контейнер БД.");
            throw;
        }

        app.UseHttpsRedirection();

        app.UseAuthorization();

        app.MapControllers();

        app.Run();
    }
}