using EventApi.Application.Users;
using EventApi.Presentation.Users;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace EventApi.IntegrationTests
{
    [Collection("GlobalCollection")]
    public class UserControllerTests
    {
        private readonly EventApiFixture _fixture;
        private readonly HttpClient _client;

        public UserControllerTests(EventApiFixture fixture)
        {
            _fixture = fixture;
            _client = fixture.HttpClient;
        }

        [Fact]
        public async Task RegisterAndLogin_ValidCredentials_ReturnsJwtTokenAndAllowsAuthorizedRequest()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();
            var registerDto = new CreateUserDto
            {
                Login = "NewUser",
                Password = "TestPa$$w0rd",
                Role = "User"
            };

            // Act
            // Регистрация через HTTP POST
            var registerResponse = await _client.PostAsJsonAsync("/api/auth/register", registerDto);
            registerResponse.EnsureSuccessStatusCode();

            // Логин через HTTP POST
            var loginDto = new LoginUserDto
            {
                Login = registerDto.Login,
                Password = registerDto.Password
            };

            var loginResponse = await _client.PostAsJsonAsync("/api/auth/login", loginDto);
            loginResponse.EnsureSuccessStatusCode();

            var authResult = await loginResponse.Content.ReadFromJsonAsync<UserLoginResponse>();
            
            // Assert 
            Assert.NotNull(authResult?.Token);

            // Проверка, что выданный токен реально работает на защищенном эндпоинте
            using var authorizedClient = _fixture.CreateHttpClient();
            authorizedClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", authResult.Token);

            var bookingsResponse = await authorizedClient.GetAsync("/api/bookings");
            Assert.Equal(HttpStatusCode.OK, bookingsResponse.StatusCode);
        }

        [Fact]
        public async Task Register_DuplicateLogin_ReturnsBadRequest()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();
            var dto = new CreateUserDto { Login = "SuperUser", Password = "StrongPassword123!", Role = "User" };

            // Act (SuperUser уже создан в ResetDatabaseAsync)
            var response = await _client.PostAsJsonAsync("/api/auth/register", dto);

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Theory]
        [InlineData("", "ValidPass123!")]
        [InlineData("ValidLogin", "123")]
        public async Task Register_InvalidData_ReturnsBadRequest(string login, string password)
        {
            // Arrange
            var dto = new CreateUserDto { Login = login, Password = password, Role = "User" };

            // Act
            var response = await _client.PostAsJsonAsync("/api/auth/register", dto);

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Theory]
        [InlineData("SimpleUser", "WrongPassword!")]
        [InlineData("NonExistentUser", "pa$sword")]
        public async Task Login_InvalidCredentials_ReturnsBadRequest(string login, string password)
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();
            var loginDto = new LoginUserDto { Login = login, Password = password };

            // Act
            var response = await _client.PostAsJsonAsync("/api/auth/login", loginDto);

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task GetAllUsers_WithoutToken_ReturnsUnauthorized()
        {
            // Arrange (клиент без авторизации)
            using var anonymousClient = _fixture.CreateHttpClient();

            // Act
            var response = await anonymousClient.GetAsync("/api/auth");

            // Assert
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task GetAllUsers_WithAdminToken_ReturnsUsersList()
        {
            // Arrange
            await _fixture.ResetDatabaseAsync();
            using var client = _fixture.CreateHttpClient();

            // Логинимся под заранее созданным в фикстуре админом
            var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new LoginUserDto
            {
                Login = "SuperUser",
                Password = "passw0rd"
            });
            var auth = await loginResponse.Content.ReadFromJsonAsync<UserLoginResponse>();

            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.Token);

            // Act
            var response = await client.GetAsync("/api/auth");

            // Assert
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var users = await response.Content.ReadFromJsonAsync<List<UserViewDto>>();
            Assert.NotNull(users);
            Assert.True(users.Count >= 2);
        }
    }
}
