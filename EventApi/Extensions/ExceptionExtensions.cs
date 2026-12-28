using EventApi.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace EventApi.Presentation.Extensions
{
    public static class ExceptionExtensions
    {
        public static ProblemDetails ToProblemDetails(this Exception exception)
        {
            return exception switch
            {
                ArgumentNullException ex => new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Отсутствует обязательный параметр",
                    Detail = $"Параметр '{ex.ParamName}' не может быть null.",
                    Type = "https://tools.ietf.org/html/rfc9110#section-15.5.1"
                },

                ArgumentException ex => new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Некорректный аргумент",
                    Detail = ex.Message,
                    Type = "https://tools.ietf.org/html/rfc9110#section-15.5.1"
                },

                InvalidOperationException ex => new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Недопустимая операция",
                    Detail = ex.Message,
                    Type = "https://tools.ietf.org/html/rfc9110#section-15.5.1"
                },

                BookingStatusException ex => new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Недопустимый статус",
                    Detail = ex.Message,
                    Type = "https://tools.ietf.org/html/rfc9110#section-15.5.1"
                },

                InvalidCredentialsException ex => new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Неверные учетные данные",
                    Detail = ex.Message,
                    Type = "https://tools.ietf.org/html/rfc9110#section-15.5.1"
                },

                UnauthenticatedException ex => new ProblemDetails
                {
                    Status = StatusCodes.Status401Unauthorized,
                    Title = "Пользователь не аутентифицирован",
                    Detail = ex.Message,
                    Type = "https://tools.ietf.org/html/rfc9110#section-15.5.2"
                },

                PermissionDeniedException ex => new ProblemDetails
                {
                    Status = StatusCodes.Status403Forbidden,
                    Title = "Недостаточно прав",
                    Detail = ex.Message,
                    Type = "https://tools.ietf.org/html/rfc9110#section-15.5.4"
                },

                NotFoundException ex => new ProblemDetails
                {
                    Status = StatusCodes.Status404NotFound,
                    Title = "Ресурс не найден",
                    Detail = ex.Message,
                    Type = "https://tools.ietf.org/html/rfc9110#section-15.5.5"
                },

                NoAvailableSeatsException ex => new ProblemDetails
                {
                    Status = StatusCodes.Status409Conflict,
                    Title = "Недостаточно свободных мест",
                    Detail = ex.Message,
                    Type = "https://www.rfc-editor.org/info/rfc9110#section-15.5.10"
                },

                BookingLimitException ex => new ProblemDetails
                {
                    Status = StatusCodes.Status409Conflict,
                    Title = "Превышен лимит бронирования",
                    Detail = ex.Message,
                    Type = "https://www.rfc-editor.org/info/rfc9110#section-15.5.10"
                },

                BookingPastEventException ex => new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Нельзя забронировать прошедшее событие",
                    Detail = ex.Message,
                    Type = "https://tools.ietf.org/html/rfc9110#section-15.5.1"
                },

                ValidationException ex => new ProblemDetails()
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Ошибка валидации",
                    Detail = string.Join(Environment.NewLine, ex.Errors.Select(kv => $"{kv.Key}: {string.Join(";", kv.Value!.Select(s => s))}")),
                    Type = "https://tools.ietf.org/html/rfc9110#section-15.5.1"
                },

                // Обработка остальных непредвиденных ошибок
                _ => new ProblemDetails
                {
                    Status = StatusCodes.Status500InternalServerError,
                    Title = "Внутренняя ошибка сервера",
                    Detail = "Произошла непредвиденная ошибка при обработке запроса.",
                    Type = "https://tools.ietf.org/html/rfc9110#section-15.5.10"
                }
            };
        }
    }
}
