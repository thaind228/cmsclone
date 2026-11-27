using CmsBase.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CmsBase.Controllers;

[AllowAnonymous]
public sealed class AuthController(PortalAccess portal) : Controller
{
    [HttpGet("dang-nhap")]
    public IActionResult Login() => Redirect(portal.LoginUrl);

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        var token = Request.Cookies[PortalAccess.CookieName];
        if (!string.IsNullOrWhiteSpace(token))
            await portal.LogoutAsync(token, cancellationToken);

        Response.Cookies.Delete(PortalAccess.CookieName, new CookieOptions
        {
            Path = "/",
            Secure = true,
            HttpOnly = true,
            SameSite = SameSiteMode.Lax
        });
        return Redirect(portal.LoginUrl);
    }
}
