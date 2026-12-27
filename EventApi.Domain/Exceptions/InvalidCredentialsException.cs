namespace EventApi.Domain.Exceptions
{
    public class InvalidCredentialsException : UnauthenticatedException
    {
        public InvalidCredentialsException() : base("Неверный логин или пароль.") { }
        public InvalidCredentialsException(string message) : base(message) { }
        public InvalidCredentialsException(string message, Exception innerException) : base(message, innerException) { }
    }
}
