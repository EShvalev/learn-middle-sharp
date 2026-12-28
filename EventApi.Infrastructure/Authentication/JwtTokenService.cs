using EventApi.Application.Common;
using EventApi.Domain.Users;
using EventApi.Infrastructure.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using System.Text;

namespace EventApi.Infrastructure.Security
{
    public class JwtTokenService : ITokenService
    {
        private readonly JwtConfigSettings _jwtOptions;

        public JwtTokenService(IOptions<JwtConfigSettings> jwtOptions)
        {
            _jwtOptions = jwtOptions.Value;
        }

        public string GenerateAccessToken(Guid userId, string login, UserRole userRole)
        {
            // 1. Claims
            var claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = userId.ToString(),
                ["role"] = userRole.ToString(), // конвертируем в строку, иначе сериализатор JWT токенов  выдаст ошибку (не умеет сам конвертировать элементы перечислений)
                [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString(),
            };

            // 2. Ключ и алгоритм подписи
            var key = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(_jwtOptions.Secret));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            // 3. Описание токена
            var descriptor = new SecurityTokenDescriptor
            {
                Issuer = _jwtOptions.Issuer,
                Audience = _jwtOptions.Audience,
                Claims = claims,
                NotBefore = DateTime.UtcNow,
                Expires = DateTime.UtcNow.AddMinutes(_jwtOptions.AccessTokenExpirationMinutes),
                IssuedAt = DateTime.UtcNow,
                SigningCredentials = creds
            };

            // 4. Генерация токена
            var token = new JsonWebTokenHandler().CreateToken(descriptor);

            return token;
        }
    }
}
