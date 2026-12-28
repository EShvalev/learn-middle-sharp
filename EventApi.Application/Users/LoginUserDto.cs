using EventApi.Domain.Users;
using System.ComponentModel.DataAnnotations;

namespace EventApi.Application.Users
{
    public sealed record LoginUserDto
    {
        [Required(ErrorMessage = "Логин пользователя обязателен.")]
        [MinLength(5, ErrorMessage = "Длина логина не должна быть меньше 5.")]
        public string? Login { get; set; }
        [Required(ErrorMessage = "Пароль пользователя обязателен.")]
        [MinLength(5, ErrorMessage = "Длина пароля не должна быть меньше 8.")]
        public string? Password { get; set; }
    }
}
