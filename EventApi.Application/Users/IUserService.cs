namespace EventApi.Application.Users
{
    public interface IUserService
    {
        public Task<List<UserViewDto>> GetUsersAsync(CancellationToken ct = default);
        public Task<UserDto> GetUserByLoginAsync(string login, CancellationToken ct = default);
        public Task<UserViewDto> RegisterUserAsync(CreateUserDto dto, CancellationToken ct = default);
        public Task<string> AuthenticateUserAsync(string login, string password, CancellationToken ct = default);
    }
}
