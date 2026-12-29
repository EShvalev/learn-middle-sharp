using EventApi.Application;
using EventApi.Extensions;
using EventApi.Infrastructure;

namespace EventApi.Presentation;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // 1. Composition Root: подключаем слои Application и Infrastructure
        builder.Services
            .AddApplication()
            .AddInfrastructure(builder.Configuration, builder.Environment)
            .AddPresentation(builder.Configuration);


        var app = builder.Build();

        // Регистрируем глобальный обработчик ошибок
        app.UseMiddleware<GlobalExceptionHandlingMiddleware>();

        // Если текущее окружение Development, выполняем настройку UI документации Swagger/OpenApi
        if (app.Environment.IsDevelopment())
        {
            app.UseOpenApiDocumentation();
        }

        // Гарантируем создание объектов БД, если еще не созданы
        app.Services.ApplyMigrations();

        app.UseHttpsRedirection();

        app.UseAuthentication();
        app.UseAuthorization();

        app.MapControllers();

        app.Run();
    }
}