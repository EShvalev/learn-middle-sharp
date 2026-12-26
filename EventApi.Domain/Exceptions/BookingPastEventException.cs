namespace EventApi.Domain.Exceptions
{
    public class BookingPastEventException : Exception
    {
        public BookingPastEventException() : base("Нельзя забронировать прошедшее событие.") { }
        public BookingPastEventException(string message) : base(message) { }
        public BookingPastEventException(string message, Exception innerException) : base(message, innerException) { }
    }
}
