using BookingApi.Api.Extensions;
using BookingApi.Application.Contracts;
using BookingApi.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookingApi.Api.Controllers;

[ApiController]
[Route("api/bookings")]
[Authorize]
[Produces("application/json")]
public sealed class BookingsController(IBookingService bookings) : ControllerBase
{
    /// <summary>Books a slot for the signed-in user.</summary>
    /// <response code="201">The booking was confirmed.</response>
    /// <response code="409">Someone else has just taken the slot.</response>
    [HttpPost]
    [ProducesResponseType<BookingDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BookingDto>> Create(CreateBookingRequest request, CancellationToken cancellationToken)
    {
        var result = await bookings.CreateAsync(User.GetUserId(), request, cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(Get), new { id = result.Value.Id }, result.Value)
            : this.ToProblem(result.Error);
    }

    /// <summary>Gets one of the signed-in user's bookings (admins can get any booking).</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<BookingDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BookingDto>> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await bookings.GetAsync(id, User.GetUserId(), User.IsAdmin(), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error);
    }

    /// <summary>Lists the signed-in user's bookings, newest first.</summary>
    [HttpGet("mine")]
    [ProducesResponseType<IReadOnlyList<BookingDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<BookingDto>>> Mine(CancellationToken cancellationToken) =>
        Ok(await bookings.ListMineAsync(User.GetUserId(), cancellationToken));

    /// <summary>Cancels a booking that has not started yet. The slot becomes free again.</summary>
    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var result = await bookings.CancelAsync(id, User.GetUserId(), User.IsAdmin(), cancellationToken);
        return result.IsSuccess ? NoContent() : this.ToProblem(result.Error);
    }
}
