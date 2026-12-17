using Microsoft.AspNetCore.Mvc;
using EventApi.Application.Bookings;

namespace EventApi.Presentation.Bookings
{
    [Route("api/[controller]")]
    [ApiController]

    public class BookingsController : ControllerBase
    {
        private readonly IBookingService _bookingService;

        public BookingsController(IBookingService bookingService)
        {
            _bookingService = bookingService;
        }

        [HttpGet()]
        [ProducesResponseType(typeof(List<BookingDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> GetAll(CancellationToken ct)
        {
            var bookings = await _bookingService.GetBookingsAsync(ct);
            return Ok(bookings);
        }

        // Здесь id бронирования, а не события.
        [HttpGet("{id}")]
        [ProducesResponseType(typeof(BookingDto), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> GetByIdAsync(Guid id, CancellationToken ct)
        {
            var booking = await _bookingService.GetBookingByIdAsync(id, ct);
            return Ok(booking);
        }

        // Здесь id события, а не бронирования.
        [HttpPost("~/api/Events/{id}/book")]
        [ProducesResponseType(typeof(BookingCreateResponse), StatusCodes.Status202Accepted)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
        [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> CreateAsync([FromRoute] Guid id, CancellationToken ct)
        {
            var booking = await _bookingService.CreateBookingAsync(id, ct);
            return AcceptedAtAction("GetById", new { id = booking.Id }, new BookingCreateResponse() { Id = booking.Id, EventId = booking.EventId, Status = booking.Status });
        }
    }
}
