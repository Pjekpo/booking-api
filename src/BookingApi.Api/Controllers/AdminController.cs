using BookingApi.Api.Extensions;
using BookingApi.Application.Contracts;
using BookingApi.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookingApi.Api.Controllers;

/// <summary>Endpoints for the coach: services, working hours, blocked days and reports.</summary>
[ApiController]
[Route("api/admin")]
[Authorize(Policy = AuthenticationSetup.AdminPolicy)]
[Produces("application/json")]
public sealed class AdminController(
    IServiceCatalogService catalog,
    IAvailabilityService availability,
    IReportingService reporting) : ControllerBase
{
    /// <summary>Lists every service, including deactivated ones.</summary>
    [HttpGet("services")]
    [ProducesResponseType<IReadOnlyList<ServiceDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ServiceDto>>> ListServices(CancellationToken cancellationToken) =>
        Ok(await catalog.ListAsync(includeInactive: true, cancellationToken));

    /// <summary>Adds a service.</summary>
    [HttpPost("services")]
    [ProducesResponseType<ServiceDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ServiceDto>> CreateService(SaveServiceRequest request, CancellationToken cancellationToken)
    {
        var result = await catalog.CreateAsync(request, cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(ListServices), null, result.Value)
            : this.ToProblem(result.Error);
    }

    /// <summary>Updates a service.</summary>
    [HttpPut("services/{id:int}")]
    [ProducesResponseType<ServiceDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ServiceDto>> UpdateService(
        int id,
        SaveServiceRequest request,
        CancellationToken cancellationToken)
    {
        var result = await catalog.UpdateAsync(id, request, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error);
    }

    /// <summary>Deactivates a service so it can no longer be booked. Existing bookings are kept.</summary>
    [HttpDelete("services/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeactivateService(int id, CancellationToken cancellationToken)
    {
        var result = await catalog.DeactivateAsync(id, cancellationToken);
        return result.IsSuccess ? NoContent() : this.ToProblem(result.Error);
    }

    /// <summary>Weekly working hours.</summary>
    [HttpGet("availability/rules")]
    [ProducesResponseType<IReadOnlyList<AvailabilityRuleDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AvailabilityRuleDto>>> GetRules(CancellationToken cancellationToken) =>
        Ok(await availability.GetRulesAsync(cancellationToken));

    /// <summary>Replaces the weekly working hours in one go.</summary>
    [HttpPut("availability/rules")]
    [ProducesResponseType<IReadOnlyList<AvailabilityRuleDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<AvailabilityRuleDto>>> ReplaceRules(
        ReplaceAvailabilityRulesRequest request,
        CancellationToken cancellationToken)
    {
        var result = await availability.ReplaceRulesAsync(request, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error);
    }

    /// <summary>Blocked days from today onwards.</summary>
    [HttpGet("blocked-dates")]
    [ProducesResponseType<IReadOnlyList<BlockedDateDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<BlockedDateDto>>> GetBlockedDates(CancellationToken cancellationToken) =>
        Ok(await availability.GetUpcomingBlockedDatesAsync(cancellationToken));

    /// <summary>Blocks a whole day. Existing bookings that day are not cancelled automatically.</summary>
    [HttpPost("blocked-dates")]
    [ProducesResponseType<BlockedDateDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BlockedDateDto>> BlockDate(
        CreateBlockedDateRequest request,
        CancellationToken cancellationToken)
    {
        var result = await availability.BlockDateAsync(request, cancellationToken);
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetBlockedDates), null, result.Value)
            : this.ToProblem(result.Error);
    }

    /// <summary>Unblocks a day.</summary>
    [HttpDelete("blocked-dates/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UnblockDate(int id, CancellationToken cancellationToken)
    {
        var result = await availability.UnblockDateAsync(id, cancellationToken);
        return result.IsSuccess ? NoContent() : this.ToProblem(result.Error);
    }

    /// <summary>Confirmed bookings from today onwards (dbo.vw_UpcomingBookings).</summary>
    [HttpGet("bookings/upcoming")]
    [ProducesResponseType<IReadOnlyList<UpcomingBookingDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<UpcomingBookingDto>>> UpcomingBookings(CancellationToken cancellationToken) =>
        Ok(await reporting.GetUpcomingBookingsAsync(cancellationToken));

    /// <summary>Bookings and revenue per day (dbo.vw_DailyBookingSummary).</summary>
    [HttpGet("reports/daily-summary")]
    [ProducesResponseType<IReadOnlyList<DailyBookingSummaryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<DailyBookingSummaryDto>>> DailySummary(
        [FromQuery] DateOnly from,
        [FromQuery] DateOnly to,
        CancellationToken cancellationToken)
    {
        var result = await reporting.GetDailySummaryAsync(from, to, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error);
    }
}
