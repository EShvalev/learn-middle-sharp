using EventApi.Application.Common;
using System.Security.Cryptography;
using System.Text;

namespace EventApi.Infrastructure.Security
{
    public class Sha256PasswordHasher : IPasswordHasher
    {
        public string Hash(string password)
        {
            ArgumentException.ThrowIfNullOrEmpty(password);

            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(password));
            return Convert.ToHexString(bytes);
        }
        
        public bool Verify(string password, string passwordHash)
        {
            if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(passwordHash))
                return false;
            
            return Hash(password) == passwordHash;
        }
    }
}
