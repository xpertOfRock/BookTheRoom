namespace Api.Controllers
{
    /// <summary>
    /// Address &lt;-&gt; coordinates for the map pickers. The map provider key stays on the server; only signed-in
    /// users can call it, so anonymous traffic can't burn the provider's quota.
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class AddressController(IAddressService addressService) : ControllerBase
    {
        /// <summary>GET api/address/reverse?latitude=50.45&amp;longitude=30.52 — the address at a map point.</summary>
        [HttpGet("reverse")]
        [EnableRateLimiting("SlidingGet")]
        public async Task<IActionResult> Reverse([FromQuery] double latitude, [FromQuery] double longitude, CancellationToken token)
        {
            if (latitude is < -90 or > 90 || longitude is < -180 or > 180)
            {
                return BadRequest("Latitude must be between -90 and 90, longitude between -180 and 180.");
            }

            var address = await addressService.GetAddressAsync(latitude, longitude, token);

            return address is null
                ? NotFound("There is no address at this point. Move the pin closer to a building or a street.")
                : Ok(address);
        }

        /// <summary>GET api/address/search?query=8440 Sunset Blvd — places matching the text, best match first.</summary>
        [HttpGet("search")]
        [EnableRateLimiting("SlidingGet")]
        public async Task<IActionResult> Search([FromQuery] string query, [FromQuery] int limit = 5, CancellationToken token = default)
        {
            if (string.IsNullOrWhiteSpace(query) || query.Trim().Length < 3)
            {
                return BadRequest("Type at least 3 characters.");
            }

            return Ok(await addressService.SearchAsync(query, limit, token));
        }
    }
}
