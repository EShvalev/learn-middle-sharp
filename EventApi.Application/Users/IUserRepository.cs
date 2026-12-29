using EventApi.Domain.Users;

namespace EventApi.Application.Users
{
    public interface IUserRepository
    {
        public Task<IReadOnlyList<User>> GetAllAsync(CancellationToken ct = default);
        public Task<bool> ExistsByLoginAsync(string login, CancellationToken ct = default);
        public Task<User?> GetByLoginAsync(string login, CancellationToken ct = default);
        public Task<User> CreateAsync(User user, CancellationToken ct = default);
    }
}