// Controllers/AccountController.cs
using emp_demo5.Data;
using emp_demo5.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace emp_demo5.Controllers
{
    public class AccountController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<AccountController> _logger;

        public AccountController(ApplicationDbContext context, ILogger<AccountController> logger)
        {
            _context = context;
            _logger = logger;
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Login(string returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;
            return View();
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model, string returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;

            if (ModelState.IsValid)
            {
                try
                {
                    // --- UPDATED DATABASE QUERY ---
                    // Eagerly load the user's Permissions along with their Employee data.
                    var user = await _context.Users
                        .Include(u => u.Employee)
                        .Include(u => u.Permissions) // <-- This line is new
                        .FirstOrDefaultAsync(u => u.HRCode == model.HRCode && u.IsActive);

                    if (user != null && VerifyPassword(model.Password, user.PasswordHash))
                    {
                        var claims = new List<Claim>
                        {
                            new Claim(ClaimTypes.NameIdentifier, user.HRCode.ToString()),
                            new Claim(ClaimTypes.Name, user.Employee?.FullName ?? "User"),
                            new Claim(ClaimTypes.Role, user.IsAdmin ? "Admin" : "User"),
                            new Claim("FullName", user.Employee?.FullName ?? "User"), 
                            new Claim("HrCode", user.HRCode.ToString())
                        };

                        // --- NEW SECTION TO ADD PERMISSION CLAIMS ---
                        // If the user has permissions, add each one as a "Controller" claim.
                        // The authorization policy will use these claims to grant access.
                        if (user.Permissions != null)
                        {
                            foreach (var permission in user.Permissions)
                            {
                                claims.Add(new Claim("Controller", permission.ControllerName));
                            }
                        }
                        // --- END OF NEW SECTION ---

                        var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);

                        await HttpContext.SignInAsync(
                            CookieAuthenticationDefaults.AuthenticationScheme,
                            new ClaimsPrincipal(claimsIdentity),
                            new AuthenticationProperties { IsPersistent = false });

                        if (user.MustChangePassword)
                        {
                            return RedirectToAction("ChangePassword");
                        }

                        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                        {
                            return Redirect(returnUrl);
                        }

                        return RedirectToAction("Index", "Home");
                    }

                    ModelState.AddModelError(string.Empty, "Invalid HR Code or password");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error during login");
                    ModelState.AddModelError(string.Empty, "An error occurred during login. Please try again.");
                }
            }

            return View(model);
        }

        [HttpGet]
        [Authorize]
        public IActionResult ChangePassword()
        {
            return View();
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    var hrCodeClaim = User.FindFirst(ClaimTypes.NameIdentifier);
                    if (hrCodeClaim == null || !int.TryParse(hrCodeClaim.Value, out int hrCode))
                    {
                        return RedirectToAction("Login");
                    }

                    var user = await _context.Users.FirstOrDefaultAsync(u => u.HRCode == hrCode);
                    if (user == null)
                    {
                        return RedirectToAction("Login");
                    }

                    if (!VerifyPassword(model.CurrentPassword, user.PasswordHash))
                    {
                        ModelState.AddModelError("CurrentPassword", "Current password is incorrect");
                        return View(model);
                    }

                    user.PasswordHash = HashPassword(model.NewPassword);
                    user.MustChangePassword = false;
                    user.LastPasswordChangeDate = DateTime.Now;

                    await _context.SaveChangesAsync();

                    TempData["SuccessMessage"] = "Password changed successfully";
                    return RedirectToAction("Index", "Home");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error changing password");
                    ModelState.AddModelError(string.Empty, "An error occurred while changing password. Please try again.");
                }
            }

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Login", "Account");
        }

        [HttpGet]
        public IActionResult AccessDenied()
        {
            return View();
        }

        private bool VerifyPassword(string password, string storedHash)
        {
            return BCrypt.Net.BCrypt.Verify(password, storedHash);
        }

        private string HashPassword(string password)
        {
            return BCrypt.Net.BCrypt.HashPassword(password);
        }
    }
}
