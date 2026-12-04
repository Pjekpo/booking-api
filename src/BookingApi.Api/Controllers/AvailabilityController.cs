using BookingApi.Api.Extensions;
using BookingApi.Application.Contracts;
using BookingApi.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookingApi.Api.Controllers;

[ApiController]
[Route("api/availability")]
[Produces("application/json")]
public sealed class AvailabilityController(IAvailabilityService availability) : ControllerBase
{
    /// <summary>
    /// Free slots for each day in the range (inclusive, up to 62 days), from the
    /// dbo.usp_GetAvailableSlots stored procedure. A day with no slots is fully booked or blocked.
    /// </summary>
    /// <param name="from">First day, for example 2026-12-10.</param>
    /// <param name="to">Last day, for example 2026-12-20.</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType<IReadOnlyList<AvailabilityDayDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<AvailabilityDayDto>>> Get(
        [FromQuery] DateOnly from,
        [FromQuery] DateOnly to,
        CancellationToken cancellationToken)
    {
        var result = await availability.GetAvailabilityAsync(from, to, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error);
    }
}
