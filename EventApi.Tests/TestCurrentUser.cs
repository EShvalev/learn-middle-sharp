using EventApi.Application.Common;
using EventApi.Domain.Exceptions;
using EventApi.Domain.Users;

namespace EventApi.IntegrationTests
{
    public sealed class TestCurrentUser : ICurrentUser
    {
        public Guid? UserId { get; set; }
        public bool IsAuthenticated => UserId.HasValue;
        public bool IsAdmin { get; set; }

        public Guid GetRequiredUserId() => UserId ?? throw new UnauthenticatedException();

        public bool IsInRole(string role) => role == nameof(UserRole.Admin) && IsAdmin;

        // Методы для переключения контекста текущего пользователя
        public void SetUser(Guid userId, bool isAdmin = false)
        {
            UserId = userId;
            IsAdmin = isAdmin;
        }

        public void SetAnonymous()
        {
            UserId = null;
            IsAdmin = false;
        }
    }
}
