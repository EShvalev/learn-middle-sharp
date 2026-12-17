using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace EventApi.Presentation.Options
{
    public sealed class ConfigureApiBehaviorOptions : IConfigureOptions<ApiBehaviorOptions>
    {
        public void Configure(ApiBehaviorOptions options)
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

                var problemDetails = new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Ошибка валидации (ModelState)",
                    Detail = errorsString,
                    Type = "https://tools.ietf.org/html/rfc9110#section-15.5.1"
                    //Instance = context.HttpContext.Request.Path
                };

                return new BadRequestObjectResult(problemDetails);
            };
        }
    }
}
