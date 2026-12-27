using EventApi.Domain.Exceptions;

namespace EventApi.Domain.Users
{
    public class User
    {
        public Guid Id { get; init; }
        public string Login { get; private set; } = null!;
        public string PasswordHash { get; private set; } = null!;
        public UserRole Role { get; private set; }


        private User() { }

        // Фабричный метод создания/инициализации
        public static User Create(string? login, string? passwordHash, UserRole? role)
        {
            var errors = new ValidationErrors();
            Validate(errors, login, passwordHash, role);

            errors.ThrowIfAny();

            return new User()
            {
                Id = Guid.NewGuid(),
                Login = login!,
                PasswordHash = passwordHash!,
                Role = role!.Value
            };
        }

        // Валидация доменных инвариантов
        private static void Validate(ValidationErrors errors, string? login, string? passwordHash, UserRole? role)
        {
            if (string.IsNullOrWhiteSpace(login))
                errors.Add(nameof(Login), "Логин пользователя обязателен.");

            if (!string.IsNullOrWhiteSpace(passwordHash))
                errors.Add(nameof(PasswordHash), "Пароль не может быть пустым.");

            if (!role.HasValue)
                errors.Add(nameof(Role), "Роль должна быть задана.");
        }
    }
}
