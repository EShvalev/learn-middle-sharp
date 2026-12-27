namespace EventApi.Application.Users
{
    public interface IUserService
    {
        public Task<List<UserDto>> GetUsersAsync(CancellationToken ct = default);
        public Task<UserDto> GetUserByLoginAsync(string login, CancellationToken ct = default);
        public Task<UserDto> RegisterUserAsync(CreateUserDto dto, CancellationToken ct = default);
        public Task<string> AuthenticateUserAsync(string login, string password, CancellationToken ct = default);
    }
}
