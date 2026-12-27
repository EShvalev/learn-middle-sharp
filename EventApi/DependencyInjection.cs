using EventApi.Application.Common;
using EventApi.Presentation.Options;
using EventApi.Services;

namespace EventApi.Presentation
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddPresentation(this IServiceCollection services)
        {
            services.AddControllers();
            services.ConfigureOptions<ConfigureApiBehaviorOptions>();
            services.AddOpenApi();
            services.AddAuthorization();

            // Регистрируем сервисы для запроса данных текущего пользователя
            services.AddHttpContextAccessor();
            services.AddScoped<ICurrentUser, CurrentUser>();

            return services;
        }
    }
}
