using EventApi.Presentation.Options;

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

            return services;
        }
    }
}
