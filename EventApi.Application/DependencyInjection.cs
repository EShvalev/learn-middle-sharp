using EventApi.Application.Bookings;
using EventApi.Application.Events;
using EventApi.Application.Users;
using Microsoft.Extensions.DependencyInjection;

namespace EventApi.Application
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddApplication(this IServiceCollection services)
        {
            // Регистрируем бизнес сервисы как Scoped
            services.AddScoped<IEventService, EventService>();
            services.AddScoped<IBookingService, BookingService>();
            services.AddScoped<IUserService, UserService>();

            // Фоновый сервис регистрируем через AddHostedService как Singleton
            services.AddHostedService<BookingProcessingService>();

            return services;
        }
    }
}
