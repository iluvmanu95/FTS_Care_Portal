using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FTS_Care_Portal.Controllers;

[Authorize]
[Route("portal")]
public sealed class PortalController : Controller
{
    [HttpGet("")]
    [HttpGet("home")]
    public IActionResult Home() => LocalRedirect("/");

    [HttpGet("tickets")]
    public IActionResult Tickets() => LocalRedirect("/tickets" + Request.QueryString);

    [HttpGet("reviews")]
    public IActionResult Reviews() => LocalRedirect("/reviews");

    [Authorize(Roles = "Leader,Member")]
    [HttpGet("services")]
    public IActionResult Services() => LocalRedirect("/services");

    [HttpGet("updates")]
    public IActionResult Updates() => LocalRedirect("/updates");

    [Authorize(Roles = "Admin")]
    [HttpGet("customers")]
    public IActionResult Customers() => LocalRedirect("/customers");

    [Authorize(Roles = "Admin")]
    [HttpGet("users")]
    public IActionResult Users() => LocalRedirect("/users" + Request.QueryString);

    [Authorize(Roles = "Leader")]
    [HttpGet("members")]
    public IActionResult Members() => LocalRedirect("/members");

    [Authorize(Roles = "Admin,Leader")]
    [HttpGet("logs")]
    public IActionResult Logs() => LocalRedirect("/logs");
}
