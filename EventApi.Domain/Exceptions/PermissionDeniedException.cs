namespace EventApi.Domain.Exceptions
{
    public class PermissionDeniedException : Exception
    {
        public PermissionDeniedException() : base("Недосточно прав на данную операцию.") { }
        public PermissionDeniedException(string message) : base(message) { }
        public PermissionDeniedException(string message, Exception innerException) : base(message, innerException) { }
    }
}
