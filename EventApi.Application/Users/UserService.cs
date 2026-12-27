using EventApi.Application.Bookings;
using EventApi.Application.Common;
using EventApi.Domain.Events;
using EventApi.Domain.Exceptions;
using EventApi.Domain.Users;
using Microsoft.Extensions.Logging;

namespace EventApi.Application.Users
{
    public class UserService : IUserService
    {
        private readonly IUserRepository _userRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IPasswordHasher _passwordHasher;
        private readonly ITokenService _tokenService;
        private readonly ILogger<UserService> _logger;

        public UserService(
            IUserRepository userRepository,
            IUnitOfWork unitOfWork,
            IPasswordHasher passwordHasher,
            ITokenService tokenService,
            ILogger<UserService> logger
            )
        {
            _userRepository = userRepository;
            _unitOfWork = unitOfWork;
            _passwordHasher = passwordHasher;
            _tokenService = tokenService;
            _logger = logger;
        }

        public async Task<List<UserDto>> GetUsersAsync(CancellationToken ct = default)
        {
            // Список всех пользователей
            var users = await _userRepository.GetAllAsync(ct);
            var dtos = users.Select(u => new UserDto(u))
                .ToList();

            return dtos;
        }

        public async Task<UserDto> GetUserByLoginAsync(string login, CancellationToken ct = default)
        {
            var user = await _userRepository.GetByLoginAsync(login, ct);
            if (user == null)
                throw new NotFoundException($"Пользователь {login} не найден.");

            return new UserDto(user);
        }

        public async Task<UserDto> RegisterUserAsync(CreateUserDto dto, CancellationToken ct = default)
        {
            // Хешируем пароль (провки на не null и мин. длину DTO уже прошло на входе в контроллер)
            var passwordHash = _passwordHasher.Hash(dto.Password!);
            var userRole = Enum.Parse<UserRole>(dto.Role!, ignoreCase: true);

            // Создаем пользователя
            var user = User.Create(
                login: dto.Login,
                passwordHash: passwordHash,
                role: userRole
                );

            var created = await _userRepository.CreateAsync(user, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            _logger.LogInformation("Зарегистрирован пользователь {UserId}.", created.Id);
            return new UserDto(user);
        }

        public async Task<string> AuthenticateUserAsync(string login, string password, CancellationToken ct = default)
        {
            // Если пользователь не найден, будет выброшено исключение
            var userDto = await GetUserByLoginAsync(login, ct);

            // Верифицируем пару (логин, пароль)
            if (!_passwordHasher.Verify(login, password))
                throw new InvalidCredentialsException("Неверный логин или пароль.");

            // Создаем токен авторизации
            var token = _tokenService.GenerateAccessToken(userDto.Id, userDto.Login, userDto.Role);
            return token;
        }
    }
}
