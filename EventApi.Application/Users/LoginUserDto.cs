using EventApi.Domain.Users;
using System.ComponentModel.DataAnnotations;

namespace EventApi.Application.Users
{
    public sealed record LoginUserDto
    {
        [Required(ErrorMessage = "Логин пользователя обязателен.")]
        public string? Login { get; set; }
        [Required(ErrorMessage = "Пароль пользователя обязателен.")]
        public string? Password { get; set; }
    }
}
