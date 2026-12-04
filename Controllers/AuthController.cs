using FTS_Care_Portal.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace FTS_Care_Portal.Controllers;

[Route("auth")]
[ValidateAntiForgeryToken]
public sealed class AuthController(AuthService auth) : Controller
{
    private const string OtpPage = "/login?step=otp";

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromForm] IFormCollection form)
    {
        if (auth.Current(User, false) is not null)
            return LocalRedirect("/");

        try
        {
            var challenge = await auth.Start(form["email"].ToString(), form["password"].ToString(), ReadChallenge(), HttpContext);
            Response.Cookies.Append(AuthService.OtpCookie, challenge.ToString(), new CookieOptions
            {
                HttpOnly = true,
                Secure = Request.IsHttps,
                SameSite = SameSiteMode.Strict,
                MaxAge = TimeSpan.FromMinutes(30)
            });
            return LocalRedirect(OtpPage);
        }
        catch (PortalException error)
        {
            return FormError("/login", error.Message);
        }
    }

    [HttpPost("verify")]
    public async Task<IActionResult> Verify([FromForm] IFormCollection form)
    {
        try
        {
            var code = form.TryGetValue("code", out var legacyCode)
                ? legacyCode.ToString()
                : string.Concat(Enumerable.Range(1, 6).Select(digit => form[$"digit{digit}"].ToString()));
            var principal = auth.Verify(ReadChallenge(), code);
            Response.Cookies.Delete(AuthService.OtpCookie);
            await HttpContext.SignInAsync("Portal", principal);
            return LocalRedirect("/");
        }
        catch (PortalException error)
        {
            return FormError(OtpPage, error.Message);
        }
    }

    [HttpPost("resend")]
    public async Task<IActionResult> Resend()
    {
        try
        {
            var sent = await auth.Resend(ReadChallenge(), HttpContext);
            return LocalRedirect(sent ? OtpPage + "&sent=true" : OtpPage);
        }
        catch (PortalException error)
        {
            return FormError(OtpPage, error.Message);
        }
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        auth.SignOut(User);
        await HttpContext.SignOutAsync("Portal");
        return LocalRedirect("/login");
    }

    [HttpPost("activate")]
    public IActionResult Activate([FromForm] IFormCollection form)
    {
        if (!Guid.TryParse(form["token"], out var token))
            return BadRequest("Link kích hoạt không hợp lệ.");

        var page = QueryHelpers.AddQueryString("/activate", "token", form["token"].ToString());
        if (form["password"] != form["confirmation"])
            return FormError(page, "Mật khẩu xác nhận không khớp.");

        try
        {
            auth.Activate(token, form["password"].ToString());
            return LocalRedirect("/login?activated=true");
        }
        catch (PortalException error)
        {
            return FormError(page, error.Message);
        }
    }

    private Guid ReadChallenge() => Guid.TryParse(Request.Cookies[AuthService.OtpCookie], out var key) ? key : Guid.Empty;

    private IActionResult FormError(string page, string message) =>
        LocalRedirect(QueryHelpers.AddQueryString(page, "error", message));
}
