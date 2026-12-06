using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace WebApplication1.Controllers;

[AllowAnonymous]
[Route("Errors")]
public sealed class ErrorsController : Controller
{
    [HttpGet("404")]
    public IActionResult NotFoundPage()
    {
        Response.StatusCode = StatusCodes.Status404NotFound;
        return View("~/Views/Errors/NotFound.cshtml");
    }

    [HttpGet("500")]
    public IActionResult ServerError()
    {
        Response.StatusCode = StatusCodes.Status500InternalServerError;
        ViewData["RequestId"] = HttpContext.TraceIdentifier;
        return View("~/Views/Errors/ServerError.cshtml");
    }
}
