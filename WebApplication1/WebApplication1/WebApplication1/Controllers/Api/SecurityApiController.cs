using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Antiforgery;

namespace WebApplication1.Controllers.Api;

[ApiController]
[Route("api/v1/security")]
[Produces("application/json")]
[Authorize]
public sealed class SecurityApiController : ControllerBase
{
    private readonly IAntiforgery _antiforgery;

    public SecurityApiController(IAntiforgery antiforgery) => _antiforgery = antiforgery;

    [HttpGet("csrf-token")]
    public IActionResult GetCsrfToken()
    {
        var tokens = _antiforgery.GetAndStoreTokens(HttpContext);
        return Ok(new { token = tokens.RequestToken });
    }
}
