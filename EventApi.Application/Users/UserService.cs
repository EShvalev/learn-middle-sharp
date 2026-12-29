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

        public async Task<List<UserViewDto>> GetUsersAsync(CancellationToken ct = default)
        {
            // Список всех пользователей
            var users = await _userRepository.GetAllAsync(ct);
            var dtos = users.Select(u => new UserViewDto(u))
                .ToList();

            return dtos;
        }

        public async Task<UserDto> GetUserByLoginAsync(string login, CancellationToken ct = default)
        {
            var user = await _userRepository.GetByLoginAsync(login, ct);
            if (user == null)
                throw new InvalidCredentialsException("Неверный логин или пароль."); // используем имеенно этот тип исключения чтобы усложнить проблему при атаке перебором

            return new UserDto(user);
        }

        public async Task<UserViewDto> RegisterUserAsync(CreateUserDto dto, CancellationToken ct = default)
        {
            // Проверяем, что пользователя с таким логином нет, чтобы не выбрасывать необработанный DbUpdateException из-за нарушения уникальности по полю login в БД
            if (await _userRepository.ExistsByLoginAsync(dto.Login!, ct))
                throw new ValidationException("Логин", $"Пользователь с логином '{dto.Login}' уже существует.");

            // Хешируем пароль (проверки полей DTO на не-null и мин. длину были на входе в контроллер)
            var passwordHash = _passwordHasher.Hash(dto.Password!);
            // Если роль не задана в dto, по умолчанию применяется UserRole.User
            var userRole = dto.Role != null ? Enum.Parse<UserRole>(dto.Role!, ignoreCase: true) : UserRole.User;

            // Создаем пользователя
            var user = User.Create(
                login: dto.Login,
                passwordHash: passwordHash,
                role: userRole
                );

            var created = await _userRepository.CreateAsync(user, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            _logger.LogInformation("Зарегистрирован пользователь {UserId}.", created.Id);
            return new UserViewDto(user);
        }

        public async Task<string> AuthenticateUserAsync(string login, string password, CancellationToken ct = default)
        {
            // Если пользователь не найден, будет выброшено исключение
            var userDto = await GetUserByLoginAsync(login, ct);

            // Верифицируем пару (логин, пароль)
            if (!_passwordHasher.Verify(password, userDto.PasswordHash))
                throw new InvalidCredentialsException("Неверный логин или пароль.");

            // Создаем токен авторизации
            var token = _tokenService.GenerateAccessToken(userDto.Id, userDto.Login, userDto.Role);
            return token;
        }
    }
}
