using EventApi.Domain.Users;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace EventApi.Application.Users
{
    public sealed record UserDto
    {
        public required Guid Id { get; set; }
        public required string Login { get; set; }
        public required string PasswordHash { get; set; }
        public required UserRole Role { get; set; }

        // Для тестов (System.Text.Json будет использовать этот конструктор)
        [JsonConstructor]
        public UserDto() { }

        [SetsRequiredMembers]
        public UserDto(User user)
        {
            Id = user.Id;
            Login = user.Login;
            PasswordHash = user.PasswordHash;
            Role = user.Role;
        }
    }
}
