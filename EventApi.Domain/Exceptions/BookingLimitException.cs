namespace EventApi.Domain.Exceptions
{
    public class BookingLimitException : Exception
    {
        public BookingLimitException() : base("Превышен лимит бронирования для данного пользователя.") { }
        public BookingLimitException(string message) : base(message) { }
        public BookingLimitException(string message, Exception innerException) : base(message, innerException) { }
    }
}
