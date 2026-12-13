using System.Security.Claims;
using BizLayer.Interfaces;
using BizLayer.ViewModel;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizLedger.Web.Controllers;

public sealed class AccountController : Controller
{
    private readonly IAuthService _authService;

    public AccountController(IAuthService authService)
    {
        _authService = authService;
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> Login(bool showForm = false)
    {
        if (User.Identity?.IsAuthenticated == true && !showForm)
        {
            return Redirect("/Home/Index");
        }

        var companies = await _authService.GetActiveCompaniesAsync();
        return View(new LoginViewModel
        {
            Companies = companies,
            CompanyId = companies.FirstOrDefault()?.CompanyId ?? 0
        });
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> PortfolioLogo()
    {
        var company = (await _authService.GetActiveCompaniesAsync()).FirstOrDefault();
        return Ok(new { logoUrl = company?.LogoUrl ?? "/img/default-logo.png" });
    }

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> Login(string userName, string password, int companyId)
    {
        var result = await _authService.AuthenticateAsync(userName, password, companyId);
        if (result is null)
        {
            return Json(new { success = false, data = (object?)null, message = "Invalid or inactive account.", code = "AUTH_FAILED" });
        }

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, result.UserId.ToString()),
            new Claim(ClaimTypes.Name, result.FullName),
            new Claim(ClaimTypes.Role, result.Role),
            new Claim("role", result.Role),
            new Claim("userName", result.UserName),
            new Claim("companyId", result.CompanyId.ToString()),
            new Claim("company", result.CompanyName),
            new Claim("logo", result.LogoUrl ?? "/img/default-logo.png"),
            new Claim("loginBackground", result.LoginBackgroundUrl ?? "/img/default-login-bg.png"),
            new Claim("loginBackgroundOpacity", result.LoginBackgroundOpacity.ToString(System.Globalization.CultureInfo.InvariantCulture))
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = false, AllowRefresh = true });

        return Json(new { success = true, data = new { redirectUrl = "/Home/Index" }, message = "Login successful.", code = "OK" });
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult AccessDenied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }
}
