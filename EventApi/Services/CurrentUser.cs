using EventApi.Application.Common;
using EventApi.Domain.Exceptions;
using EventApi.Domain.Users;
using System.Security.Claims;

namespace EventApi.Services
{
    public class CurrentUser : ICurrentUser
    {
        private IHttpContextAccessor _httpContextAccessor;

        public CurrentUser(IHttpContextAccessor httpContextAccessor)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        private ClaimsPrincipal? User => _httpContextAccessor.HttpContext?.User;

        public bool IsAuthenticated => User?.Identity?.IsAuthenticated ?? false;

        public Guid? UserId
        {
            get
            {
                var userIdClaim = User?.FindFirstValue(ClaimTypes.NameIdentifier) ?? User?.FindFirstValue("sub");

                return Guid.TryParse(userIdClaim, out var userId) ? userId : null;
            }
        }

        public Guid GetRequiredUserId() => UserId ?? throw new UnauthenticatedException("Пользователь не аутентифицирован.");

        public bool IsAdmin => IsInRole(nameof(UserRole.Admin));

        public bool IsInRole(string role) => User?.IsInRole(role) ?? false;
    }
}
