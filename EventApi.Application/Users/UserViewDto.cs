using EventApi.Domain.Users;
using System.Diagnostics.CodeAnalysis;

namespace EventApi.Application.Users
{
    public sealed record UserViewDto
    {
        public required Guid Id { get; set; }
        public required string Login { get; set; }
        public required UserRole Role { get; set; }

        [SetsRequiredMembers]
        public UserViewDto(User user)
        {
            Id = user.Id;
            Login = user.Login;
            Role = user.Role;
        }
    }
}
