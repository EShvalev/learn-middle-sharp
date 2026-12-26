using EventApi.Domain.Users;

namespace EventApi.Application.Common
{
    public interface ITokenService
    {
        public string GenerateAccessToken(Guid userId, string login, UserRole role);
    }
}
