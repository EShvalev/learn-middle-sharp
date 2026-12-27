namespace EventApi.Domain.Exceptions
{
    public class UnauthenticatedException : Exception
    {
        public UnauthenticatedException() : base("Пользователь не аутентифицирован.") { }
        public UnauthenticatedException(string message) : base(message) { }
        public UnauthenticatedException(string message, Exception innerException) : base(message, innerException) { }
    }
}
