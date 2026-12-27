using EventApi.Domain.Users;
using System.ComponentModel.DataAnnotations;
using System.Net.NetworkInformation;

namespace EventApi.Application.Users
{
    public sealed record CreateUserDto : IValidatableObject
    {
        [Required(ErrorMessage = "Логин пользователя обязателен.")]
        [MinLength(5, ErrorMessage = "Длина логина не должна быть меньше 5.")]
        public string? Login { get; set; }
        [Required(ErrorMessage = "Пароль пользователя обязателен.")]
        [MinLength(5, ErrorMessage = "Длина пароля не должна быть меньше 8.")]
        public string? Password { get; set; }
        [Required(ErrorMessage = "Роль пользователя обязательна.")]
        //[EnumDataType(typeof(UserRole), ErrorMessage = "Некорректная роль пользователя.")]
        public string? Role { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            List<ValidationResult> errors = new List<ValidationResult>();

            // Роль передается в строковом виде, здесь проверяем на соответствие допустимым значениям UserRole
            var isRole = Enum.GetValues<UserRole>()
                .Any(role => role.ToString() == this.Role);
            if (!isRole)
            {
                errors.Add(new ValidationResult("Некорректная роль пользователя.", ["Роль"]));
            }

            return errors;
        }
    }

}
