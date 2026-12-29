using EventApi.Application.Users;
using EventApi.Domain.Users;
using EventApi.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EventApi.Infrastructure.Repositories
{
    public class UserRepository : IUserRepository
    {
        private readonly AppDbContext _context;

        public UserRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<IReadOnlyList<User>> GetAllAsync(CancellationToken ct = default) =>
            await _context.Users
                .AsNoTracking()
                .AsQueryable()
                .ToListAsync(ct);

        public async Task<bool> ExistsByLoginAsync(string login, CancellationToken ct = default)
        {
            return await _context.Users.AnyAsync(u => u.Login == login, ct);
        }

        public async Task<User?> GetByLoginAsync(string login, CancellationToken ct = default)
        {
            return await _context.Users.FirstOrDefaultAsync(u => u.Login == login, ct);
        }

        public Task<User> CreateAsync(User user, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            ct.ThrowIfCancellationRequested();

            _context.Users.Add(user);
            return Task.FromResult(user);
        }
    }
}
