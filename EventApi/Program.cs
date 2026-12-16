using EventApi.Application;
using EventApi.Application.Bookings;
using EventApi.Application.Common;
using EventApi.Application.Events;
using EventApi.DataAccess.Persistence;
using EventApi.DataAccess.Repositories;
using EventApi.Infrastructure;
using EventApi.Presentation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventApi;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // 1. Composition Root: подключаем слои Application и Infrastructure
        builder.Services
            .AddApplication()
            .AddInfrastructure(builder.Configuration, builder.Environment);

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

        builder.Services.AddOpenApi(); //вместо AddSwaggerGen();


        var app = builder.Build();

        // Регистрируем глобальный обработчик ошибок
        app.UseMiddleware<GlobalExceptionHandlingMiddleware>();

        // Configure the HTTP request pipeline.
        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi(); //вместо UseSwagger();
            app.UseSwaggerUI(c => c.SwaggerEndpoint("/openapi/v1.json", "Open Api V1"));
        }

        // Гарантируем создание объектов БД, если еще не созданы
        app.Services.ApplyMigrations();

        app.UseHttpsRedirection();

        app.UseAuthorization();

        app.MapControllers();

        app.Run();
    }
}