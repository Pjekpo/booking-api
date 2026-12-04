using BookingApi.Application.Contracts;
using BookingApi.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookingApi.Api.Controllers;

[ApiController]
[Route("api/services")]
[Produces("application/json")]
public sealed class ServicesController(IServiceCatalogService catalog) : ControllerBase
{
    /// <summary>Lists the services a client can book.</summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType<IReadOnlyList<ServiceDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ServiceDto>>> List(CancellationToken cancellationToken) =>
        Ok(await catalog.ListAsync(includeInactive: false, cancellationToken));
}
