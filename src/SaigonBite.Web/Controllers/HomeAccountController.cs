using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaigonBite.Core.Abstractions;
using SaigonBite.Core.Accounts;
using SaigonBite.Core.Domain;
using SaigonBite.Core.Hubs;
using SaigonBite.Web.Infrastructure;
using SaigonBite.Web.Models;

namespace SaigonBite.Web.Controllers;

public class HomeController : AppController
{
    private readonly HubService _hubs;
    public HomeController(HubService hubs) => _hubs = hubs;

    /// <summary>Customer home: hubs with live load (Quiet Kitchen / protected badges).</summary>
    public IActionResult Index()
    {
        if (User.IsInRole(Roles.Kitchen)) return RedirectToAction("Index", "Kitchen");
        if (User.IsInRole(Roles.Shipper)) return RedirectToAction("Index", "Shipper");
        if (User.IsInRole(Roles.Admin)) return RedirectToAction("Index", "Admin");
        return View(_hubs.ListForCustomers());
    }

    /// <summary>NFR3 language switch (English / Vietnamese).</summary>
    public IActionResult SetLanguage(string lang, string? returnUrl)
    {
        Response.Cookies.Append("lang", lang == "vi" ? "vi" : "en", new CookieOptions { Expires = DateTimeOffset.UtcNow.AddYears(1), IsEssential = true });
        return LocalRedirect(string.IsNullOrEmpty(returnUrl) ? "/" : returnUrl);
    }

    public IActionResult Error() => View(model: Activity.Current?.Id ?? HttpContext.TraceIdentifier);
}

public class AccountController : AppController
{
    private readonly AccountService _accounts;
    private readonly IUserRepository _users;
    public AccountController(AccountService accounts, IUserRepository users) { _accounts = accounts; _users = users; }

    [HttpGet] public IActionResult Login(string? returnUrl) => View(new LoginForm { ReturnUrl = returnUrl });

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginForm form)
    {
        if (!ModelState.IsValid) return View(form);
        var user = _accounts.Login(form.LoginName, form.Password);
        if (user is null)
        {
            ModelState.AddModelError("", "Wrong login or password, or the account is not verified.");
            return View(form);
        }
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.DisplayName),
            new(ClaimTypes.Role, user.Role.ToString())
        };
        if (user.HubId is int hub) claims.Add(new Claim(ClaimsExtensions.HubClaim, hub.ToString()));
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)));
        if (!string.IsNullOrEmpty(form.ReturnUrl) && Url.IsLocalUrl(form.ReturnUrl)) return LocalRedirect(form.ReturnUrl);
        return RedirectToAction("Index", "Home");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        HttpContext.Session.Clear();
        return RedirectToAction("Index", "Home");
    }

    public IActionResult Register() => View();

    [HttpGet] public IActionResult RegisterLocal() => View(new RegisterLocalForm());

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult RegisterLocal(RegisterLocalForm form)
    {
        if (!ModelState.IsValid) return View(form);
        try
        {
            var r = _accounts.RegisterLocal(form.Phone, form.DisplayName, form.Password);
            TempData["SimCode"] = r.VerificationCode;
            return RedirectToAction(nameof(Verify), new { userId = r.User.Id, channel = "SMS" });
        }
        catch (BusinessRuleException ex) { ModelState.AddModelError("", Describe(ex)); return View(form); }
    }

    [HttpGet] public IActionResult RegisterTourist() => View(new RegisterTouristForm());

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult RegisterTourist(RegisterTouristForm form)
    {
        if (!ModelState.IsValid) return View(form);
        try
        {
            var r = _accounts.RegisterTourist(form.Passport, form.Nationality, form.Email, form.DisplayName, form.Password);
            TempData["SimCode"] = r.VerificationCode;
            return RedirectToAction(nameof(Verify), new { userId = r.User.Id, channel = "Email" });
        }
        catch (BusinessRuleException ex) { ModelState.AddModelError("", Describe(ex)); return View(form); }
    }

    [HttpGet]
    public IActionResult Verify(int userId, string channel = "SMS") =>
        View(new VerifyForm { UserId = userId, Channel = channel, SimulatedCode = TempData["SimCode"] as string ?? _users.GetById(userId)?.PendingVerificationCode });

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Verify(VerifyForm form)
    {
        try
        {
            _accounts.Verify(form.UserId, form.Code);
            Success("Account verified. Please log in.");
            return RedirectToAction(nameof(Login));
        }
        catch (Exception ex) when (ex is BusinessRuleException or NotFoundException)
        {
            ModelState.AddModelError("", Describe(ex));
            return View(form);
        }
    }

    public IActionResult AccessDenied() => View();
}
