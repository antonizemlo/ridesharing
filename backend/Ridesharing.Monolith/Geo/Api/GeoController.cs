using Microsoft.AspNetCore.Mvc;
using Ridesharing.Monolith.Geo.Service;
using Ridesharing.Monolith.Geo.Service.Dto.Request;
using Ridesharing.Monolith.Geo.Service.Dto.Response;

namespace Ridesharing.Monolith.Geo.Api;

[ApiController]
[Route("api/geo")]
[Produces("application/json")]
public sealed class GeoController(IGeoService geoService) : ControllerBase
{
    /// <summary>
    /// Searches places (cities, towns, villages) by label.
    /// </summary>
    /// <param name="label">Full or partial place name to search for.</param>
    /// <response code="200">Matching places with their IDs and labels.</response>
    /// <response code="400">Query parameter 'label' is missing or empty.</response>
    [HttpGet("places")]
    [ProducesResponseType<SearchLocationsResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<SearchLocationsResponseDto>> SearchPlacesAsync([FromQuery] string label)
    {
        if (string.IsNullOrWhiteSpace(label))
        {
            return BadRequest("Query parameter 'label' is required.");
        }

        var result = await geoService.SearchLocationsAsync(new SearchLocationsRequestDto(label, "place"));
        return Ok(result);
    }

    /// <summary>
    /// Searches street addresses by label.
    /// </summary>
    /// <param name="label">Full or partial street address to search for.</param>
    /// <response code="200">Matching addresses with their IDs and labels.</response>
    /// <response code="400">Query parameter 'label' is missing or empty.</response>
    [HttpGet("addresses")]
    [ProducesResponseType<SearchLocationsResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<SearchLocationsResponseDto>> SearchAddressesAsync([FromQuery] string label)
    {
        if (string.IsNullOrWhiteSpace(label))
        {
            return BadRequest("Query parameter 'label' is required.");
        }

        var result = await geoService.SearchLocationsAsync(new SearchLocationsRequestDto(label, "address"));
        return Ok(result);
    }

    /// <summary>
    /// Returns full route details (start/end points, polyline, distance, duration) by route ID.
    /// </summary>
    /// <param name="id">Unique identifier of the saved route.</param>
    /// <response code="200">Full details of the requested route.</response>
    /// <response code="404">No route exists with the specified ID.</response>
    [HttpGet("routes/{id:guid}")]
    [ProducesResponseType<RouteDetailsResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RouteDetailsResponseDto>> GetRouteByIdAsync(Guid id)
    {
        var route = await geoService.GetRouteByIdAsync(new GetRouteByIdRequestDto(id));
        return route is null ? NotFound() : Ok(route);
    }
}
